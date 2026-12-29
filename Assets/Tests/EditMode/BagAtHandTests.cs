using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What lies in the bag on the back is at hand (Inventory.Worn): every job takes it, the hands first, and nothing is lost or doubled.</summary>
    public class BagAtHandTests
    {
        private const string Frame = "bag_framepack_large_crafted";

        /// <summary>A survivor with empty hands, a workbench beside them and <paramref name="inBag"/> in the bag on the back.</summary>
        private static GameSession Session(params (string id, int n)[] inBag)
        {
            GameSession s = TestSupport.NewSession(43);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            TestSupport.Build(s.World, "workbench", s.Player.Position + new Vec3(2f, 0f, 0f));
            Assert.IsTrue(s.Player.Inventory.TryAdd(Frame, 1));
            OpResult r = s.UseItem(Own(s, Frame));
            Assert.IsTrue(r.Ok, r.Message);
            foreach ((string id, int n) in inBag) Pack(s, id, n);
            return s;
        }

        private static void Pack(GameSession s, string id, int n)
        {
            Assert.IsTrue(s.Player.Inventory.TryAdd(id, n), id);
            OpResult r = s.PutInWornBag(Own(s, id));
            Assert.IsTrue(r.Ok, id + ": " + r.Message);
            Assert.AreEqual(0, s.Player.Inventory.Count(id), id);
        }

        private static int Own(GameSession s, string id) =>
            Enumerable.Range(0, s.Player.Inventory.SlotCount).Where(i => s.Player.Inventory.GetSlot(i).ItemId == id).DefaultIfEmpty(-1).First();

        private static int AtHand(GameSession s, string id) =>
            Enumerable.Range(0, s.Player.Inventory.SlotsAtHand).Where(i => s.Player.Inventory.GetSlot(i).ItemId == id).DefaultIfEmpty(-1).First();

        private static int InBag(GameSession s, string id) => BagRules.Contents(s.WornBag).Where(x => x.ItemId == id).Sum(x => x.Quantity);

        /// <summary>The backpack and the bag share one limit, whatever came out of the bag and how.</summary>
        private static void LimitHolds(GameSession s) => Assert.AreEqual(s.CarryMax - s.WornLoad, s.Player.Inventory.MaxWeight, 1e-2f, "one limit for the backpack and the bag");

        private static VehicleState Car(GameSession s, string key)
        {
            VehicleState v = s.World.Vehicles.Values.First(x => x.SeedKey == key);
            s.Player.Position = v.Position + new Vec3(1.6f, 0f, 0f);
            v.Locked = false;
            return v;
        }

        // ------------------------------------------------------------------ the inventory

        [Test]
        public void Amounts_ComeOutOfTheHandsFirst_ThenOutOfTheBag()
        {
            GameSession s = Session(("wood", 5));
            Inventory inv = s.Player.Inventory;
            Assert.IsTrue(inv.TryAdd("wood", 3));
            Assert.AreEqual(3, inv.Count("wood"), "the backpack alone");
            Assert.AreEqual(5, inv.CountWorn("wood"));
            Assert.AreEqual(8, inv.Available("wood"));
            Assert.IsFalse(inv.TryRemove("wood", 9));
            Assert.AreEqual(8, inv.Available("wood"), "nothing goes when there is not enough");

            Assert.IsTrue(inv.TryRemove("wood", 2));
            Assert.AreEqual(1, inv.Count("wood"));
            Assert.AreEqual(5, InBag(s, "wood"), "the hands had enough");
            var taken = new List<ItemStack>();
            Assert.IsTrue(inv.TryTake("wood", 4, taken));
            Assert.AreEqual(4, taken.Sum(t => t.Quantity));
            Assert.AreEqual(0, inv.Count("wood"));
            Assert.AreEqual(2, InBag(s, "wood"));
            LimitHolds(s);
            Assert.IsTrue(inv.TryConsume(new[] { new ItemAmount("wood", 1), new ItemAmount("wood", 1) }));
            Assert.AreEqual(0, inv.Available("wood"));
            Assert.AreEqual(inv.SlotCount, inv.SlotsAtHand, "an empty stack leaves no gap");
            LimitHolds(s);
        }

        [Test]
        public void ReservedItems_StayReserved_AndTheBagIsNotPromisedToAnybody()
        {
            GameSession s = Session(("nails", 6));
            Inventory inv = s.Player.Inventory;
            Assert.IsTrue(inv.TryAdd("nails", 4));
            Assert.IsFalse(inv.TryReserveItems("nails", 5, out _), "a reservation is for what lies in the inventory itself");
            Assert.IsTrue(inv.TryReserveItems("nails", 4, out ReservationToken token));
            Assert.AreEqual(6, inv.Available("nails"));
            Assert.IsTrue(inv.TryRemove("nails", 6), "all of it out of the bag");
            Assert.AreEqual(4, inv.Count("nails"), "the reserved ones still lie there");
            Assert.IsFalse(inv.TryRemove("nails", 1));
            Assert.IsTrue(inv.CommitOutgoing(token, new List<ItemStack>()));
            Assert.AreEqual(0, inv.Available("nails"));
        }

        [Test]
        public void WithTheBagTakenOff_ItsThingsAreOutOfReach_AndComeBackWithIt()
        {
            GameSession s = Session(("cloth", 4));
            Assert.IsTrue(s.CheckRecipe("bandage").CanCraft);
            int at = WornBags.Index(s.Player.Worn, s.Content.Items);
            Assert.IsTrue(s.TakeOff(at).Ok);
            Assert.AreEqual(0, s.Player.Inventory.Available("cloth"), "a bag in the backpack has to be opened first, as before");
            Assert.AreEqual(s.Player.Inventory.SlotCount, s.Player.Inventory.SlotsAtHand);
            Assert.IsFalse(s.CheckRecipe("bandage").CanCraft);
            Assert.IsTrue(s.UseItem(Own(s, Frame)).Ok);
            Assert.AreEqual(4, s.Player.Inventory.Available("cloth"));
        }

        [Test]
        public void AfterLoading_TheBagIsAtHandAgain()
        {
            GameSession s = Session(("cloth", 4));
            var warnings = new List<string>();
            var back = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "t", 0), TestSupport.Content, warnings));
            Assert.IsEmpty(warnings);
            Assert.AreEqual(4, back.Player.Inventory.Available("cloth"));
            Assert.IsTrue(back.Craft("bandage").Ok);
            Assert.AreEqual(2, InBag(back, "cloth"));
        }

        [Test]
        public void WhatCannotBeUsed_GoesBackIntoTheBagWhenTheHandsAreFull()
        {
            GameSession s = Session(("cloth", 4));
            Inventory inv = s.Player.Inventory;
            var taken = new List<ItemStack>();
            Assert.IsTrue(inv.TryTake("cloth", 2, taken));
            string filler = s.Content.Items.All.First(d => d.MaxStack == 1 && d.Weight <= 0.1f && d.Container == null).Id;
            inv.MaxWeight = 0f;
            for (int i = 0; i < inv.SlotCount; i++) if (inv.GetSlot(i).IsEmpty) inv.SetSlotRaw(i, new ItemStack(filler, 1, 0));
            Assert.IsTrue(inv.PutBack(taken[0]));
            Assert.AreEqual(4, inv.Available("cloth"));
            Assert.AreEqual(0, inv.Count("cloth"));
        }

        [Test]
        public void Transfers_ReachIntoTheBag_AndLoseNothingAtAFullCrate()
        {
            GameSession s = Session(("wood", 10));
            Inventory inv = s.Player.Inventory;
            Inventory crate = TestSupport.Build(s.World, "storage_crate", s.Player.Position + new Vec3(-1.5f, 0f, 0f)).Storage;
            OpResult r = s.Transfer(inv.Id, AtHand(s, "wood"), crate.Id, 4);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(4, crate.Count("wood"));
            Assert.AreEqual(6, InBag(s, "wood"));
            LimitHolds(s);
            crate.MaxWeight = crate.TotalWeight;
            Assert.IsFalse(InventoryTransfers.TryTransfer(inv, crate, "wood", 6).Ok);
            Assert.AreEqual(6, InBag(s, "wood"));
            Assert.AreEqual(4, crate.Count("wood"));
        }

        // ------------------------------------------------------------------ crafting and cooking

        [Test]
        public void Crafting_CountsTheBag_TakesTheHandsFirst_AndTheListSaysReady()
        {
            GameSession s = Session(("cloth", 3));
            s.Player.Inventory.TryAdd("cloth", 1);
            s.RecipeBook.Refresh();
            Assert.IsTrue(s.CheckRecipe("bandage").CanCraft, s.CheckRecipe("bandage").Reason);
            Assert.IsTrue(s.RecipeBook.Check("bandage").CanCraft);
            OpResult r = s.Craft("bandage");
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(0, s.Player.Inventory.Count("cloth"));
            Assert.AreEqual(2, InBag(s, "cloth"));
            s.RecipeBook.Refresh();
            Assert.AreEqual(RecipeStanding.Ready, s.RecipeBook.Find("bandage").Standing);
            TestSupport.Run(s, 3.0);
            Assert.AreEqual(1, s.Player.Inventory.Count("bandage"));
            Assert.IsTrue(s.Craft("bandage").Ok);
            s.RecipeBook.Refresh();
            Assert.AreNotEqual(RecipeStanding.Ready, s.RecipeBook.Find("bandage").Standing, "the list follows what leaves the bag");
            LimitHolds(s);
        }

        [Test]
        public void AToolInTheBag_DoesTheWork_AndWearsThere()
        {
            GameSession s = Session(("saw", 1), ("planks", 2));
            int before = s.Player.Inventory.GetSlot(AtHand(s, "saw")).Durability;
            OpResult r = s.Craft("craft_cutting_board_wooden");
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(1, InBag(s, "saw"));
            Assert.Less(s.Player.Inventory.GetSlot(AtHand(s, "saw")).Durability, before);
            Assert.AreEqual(1, InBag(s, "planks"));

            // On its last stroke it breaks, and the bag no longer holds it.
            ItemStack saw = s.Player.Inventory.GetSlot(AtHand(s, "saw"));
            saw.Durability = 1;
            s.Player.Inventory.SetSlotRaw(AtHand(s, "saw"), saw);
            Assert.IsTrue(s.Craft("craft_cutting_board_wooden").Ok);
            Assert.AreEqual(0, InBag(s, "saw"));
            Assert.AreEqual(0, InBag(s, "planks"));
            LimitHolds(s);
        }

        [Test]
        public void TheBagTakenOffInTheMiddleOfAJob_NeitherLosesNorDoublesAnything()
        {
            GameSession s = Session(("cloth", 4));
            Assert.IsTrue(s.Craft("bandage").Ok);
            TestSupport.Run(s, 0.5);
            Assert.IsTrue(s.TakeOff(WornBags.Index(s.Player.Worn, s.Content.Items)).Ok);
            TestSupport.Run(s, 3.0);
            Assert.AreEqual(1, s.Player.Inventory.Count("bandage"), "the cloth was in the work already");
            Assert.AreEqual(2, BagRules.Contents(s.Player.Inventory.GetSlot(Own(s, Frame))).Sum(x => x.Quantity), "the rest lies in the bag");

            // Canceled after the bag is off: the cloth comes back into the hands, once.
            Assert.IsTrue(s.UseItem(Own(s, Frame)).Ok);
            Assert.IsTrue(s.Craft("bandage").Ok);
            Assert.IsTrue(s.TakeOff(WornBags.Index(s.Player.Worn, s.Content.Items)).Ok);
            Assert.IsTrue(s.CancelCraft(0).Ok);
            Assert.AreEqual(2, s.Player.Inventory.Count("cloth"));
            Assert.IsEmpty(BagRules.Contents(s.Player.Inventory.GetSlot(Own(s, Frame))));
        }

        [Test]
        public void Cooking_TakesTheFoodOutOfTheBag()
        {
            GameSession s = Session(("potato", 2));
            Structure fire = TestSupport.Build(s.World, "campfire", s.Player.Position + new Vec3(-1.5f, 0f, 0f));
            fire.Heater.Fuel.TryAdd("wood", 2);
            TestSupport.Run(s, 0.5);
            OpResult r = s.Craft("bake_potato");
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(1, InBag(s, "potato"));
            TestSupport.Run(s, 7.0);
            Assert.AreEqual(1, s.Player.Inventory.Count("baked_potato"));
        }

        [Test]
        public void ACanceledJob_GoesBackIntoTheBag_WhenTheBackpackIsFull_ButNotPastWhatCanBeCarried()
        {
            GameSession s = Session(("cloth", 4));
            Inventory inv = s.Player.Inventory;
            Assert.IsTrue(s.Craft("bandage").Ok);
            string filler = s.Content.Items.All.First(d => d.MaxStack == 1 && d.Weight > 0f && d.Weight <= 0.1f && d.Container == null && !d.HasDurability).Id;
            for (int i = 0; i < inv.SlotCount; i++) if (inv.GetSlot(i).IsEmpty) inv.SetSlotRaw(i, new ItemStack(filler, 1));
            float limit = inv.MaxWeight;
            inv.MaxWeight = inv.TotalWeight;
            int units = TestSupport.TotalUnits(inv);
            Assert.AreEqual("no_space", s.CancelCraft(0).Code, "neither hands nor back can carry it");
            Assert.AreEqual(1, s.Player.Crafting.Jobs.Count);
            Assert.AreEqual(2, InBag(s, "cloth"), "and nothing has changed");
            Assert.AreEqual(units, TestSupport.TotalUnits(inv));
            inv.MaxWeight = limit;
            OpResult r = s.CancelCraft(0);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(4, InBag(s, "cloth"));
            Assert.AreEqual(units, TestSupport.TotalUnits(inv));
            LimitHolds(s);
        }

        // ------------------------------------------------------------------ building and repairing

        [Test]
        public void Building_TakesTheMaterialsOutOfTheBag()
        {
            GameSession s = Session();
            BuildingDefinition crate = s.Content.Building("storage_crate");
            foreach (ItemAmount a in crate.Cost) Pack(s, a.ItemId, a.Quantity + 1);
            Structure plan = StructureFactory.Create(s.World, crate, s.Player.Position + new Vec3(0f, 0f, 1.5f), 0f, StructureState.Blueprint);
            s.World.AddStructure(plan);
            for (int i = 0; i < 400 && !plan.IsComplete; i++)
            {
                OpResult r = s.BuildStep(plan.Id, 0.2f);
                Assert.IsTrue(r.Ok, r.Message);
            }
            Assert.IsTrue(plan.IsComplete);
            foreach (ItemAmount a in crate.Cost) Assert.AreEqual(1, InBag(s, a.ItemId), a.ItemId);
            LimitHolds(s);
        }

        [Test]
        public void Repairing_AStructure_AndAVehicle_TakesTheMaterialsAndTheToolOutOfTheBag()
        {
            GameSession s = Session(("planks", 2), ("nails", 2), ("hammer", 1), ("scrap_metal", 8));
            Structure crate = TestSupport.Build(s.World, "storage_crate", s.Player.Position + new Vec3(0f, 0f, 1.5f));
            crate.Health = 75f;
            Assert.IsTrue(s.Construction.Repair(crate, s.Player.Inventory).Ok);
            Assert.AreEqual(150f, crate.Health);
            Assert.AreEqual(0, InBag(s, "planks"));

            VehicleState car = Car(s, "vehicle:millbrook_sedan");
            car.Body = 40f;
            OpResult r = s.Vehicles.Repair(car.Id, VehicleComponent.Body);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(75f, car.Body, 1e-3f);
            Assert.AreEqual(4, InBag(s, "scrap_metal"));
            Assert.AreEqual(1, InBag(s, "hammer"));
            LimitHolds(s);
        }

        [Test]
        public void NailingUpADoor_WearsTheHammer_EvenWhenThePlanksBeforeItAreUsedUp()
        {
            GameSession s = Session(("planks", 1), ("nails", 10), ("hammer", 1));
            Structure door = TestSupport.Build(s.World, "door_interior", s.Player.Position + new Vec3(1f, 0f, 0f));
            int before = s.Player.Inventory.GetSlot(AtHand(s, "hammer")).Durability;
            for (int i = 0; i < 200 && !PlankRules.Boarded(door); i++)
            {
                OpResult r = s.BoardDoor(door.Id, 0.2);
                Assert.IsTrue(r.Ok, r.Message);
            }
            Assert.IsTrue(PlankRules.Boarded(door));
            Assert.AreEqual(0, InBag(s, "planks"));
            Assert.AreEqual(1, InBag(s, "hammer"));
            Assert.Less(s.Player.Inventory.GetSlot(AtHand(s, "hammer")).Durability, before, "the hammer moved up in the bag and is still the one that wears");
        }

        // ------------------------------------------------------------------ the garden, locks and water

        [Test]
        public void SeedsAndSpraysInTheBag_GoOnThePlot()
        {
            GameSession s = Session();
            Structure plot = TestSupport.Build(s.World, "planter_bed", s.Player.Position + new Vec3(0f, 0f, 1.5f));
            string usual = s.Content.Building("planter_bed").Farm.SeedItem;
            string seed = s.Content.Items.All.First(d => d.Seed != null && d.Id != usual).Id;
            ItemDefinition spray = s.Content.Items.All.First(d => d.Garden != null && d.Garden.Effect == GardenStats.Protect && d.Garden.Uses > 1);
            Pack(s, seed, 1);
            Pack(s, spray.Id, 1);
            Assert.AreEqual(seed, s.Farming.SeedToPlant(plot, s.Player.Inventory), "a seed that did not grow here before, and not the bed's own");
            OpResult r = s.PlantCrop(plot.Id);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(seed, plot.Crop.SeedId);
            Assert.AreEqual(0, InBag(s, seed));
            TestSupport.Run(s, 3.0);
            r = s.TreatCrop(plot.Id, spray.Id);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsTrue(plot.Crop.Protected);
            Assert.AreEqual(1f / spray.Garden.Uses, s.Player.Inventory.GetSlot(AtHand(s, spray.Id)).State.Spent, 1e-4f, "it empties where it lies");
            LimitHolds(s);
        }

        [TestCase("key_blank", "file")]
        [TestCase("file", "key_blank")]
        public void ABlankAndAFileInTheBag_CopyAKey_InEitherOrder(string first, string second)
        {
            GameSession s = Session((first, 1), (second, 1), ("cloth", 1));
            Inventory inv = s.Player.Inventory;
            Assert.IsTrue(inv.TryAddStack(new ItemStack(DoorRules.KeyItem, 1, 0, "flat 9")));
            int key = Own(s, DoorRules.KeyItem), wear = inv.GetSlot(AtHand(s, "file")).Durability;
            Assert.AreEqual("", s.CopyKeyProblem(key));

            // No room for the copy: the blank is not wasted, nor the file used.
            float limit = inv.MaxWeight;
            string filler = s.Content.Items.All.First(d => d.MaxStack == 1 && d.Weight <= 0.1f && d.Container == null && !d.HasDurability).Id;
            var filled = Enumerable.Range(0, inv.SlotCount).Where(i => inv.GetSlot(i).IsEmpty).ToList();
            foreach (int i in filled) inv.SetSlotRaw(i, new ItemStack(filler, 1));
            Assert.AreEqual("inventory_full", s.CopyKey(key).Code);
            Assert.AreEqual(1, InBag(s, "key_blank"));
            Assert.AreEqual(wear, inv.GetSlot(AtHand(s, "file")).Durability);
            foreach (int i in filled) inv.SetSlotRaw(i, ItemStack.Empty);
            Assert.AreEqual(limit, inv.MaxWeight, 1e-3f);

            TestSupport.Run(s, 10.0);
            OpResult r = s.CopyKey(key);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(2, inv.Count(DoorRules.KeyItem));
            Assert.AreEqual(0, InBag(s, "key_blank"));
            Assert.Less(inv.GetSlot(AtHand(s, "file")).Durability, wear, "the file moved up in the bag and is still the one that wears");
        }

        [Test]
        public void WaterInTheBag_IsTreated_AndPouredForTheAnimals_AndNoBottleIsLostToAFullBackpack()
        {
            GameSession s = Session();
            Inventory inv = s.Player.Inventory;
            const string tablets = "water_purification_tablets";
            string vessel = s.Content.Items.All.First(d => FluidRules.CanHold(d, s.Content.Fluid("water")) && d.Tool == null && d.Fluid.CapacityMl >= 300 && d.Fluid.CapacityMl <= 1000).Id;
            Assert.IsTrue(inv.TryAdd(vessel, 1, -1, ItemState.Default.WithFluid("water_untreated", 300)));
            Assert.IsTrue(s.PutInWornBag(Own(s, vessel)).Ok);
            Assert.IsTrue(inv.TryAdd(tablets, 1));
            OpResult r = PurifyRules.Purify(inv, Own(s, tablets), s.Content.Items, s.Content.Fluids);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual("water", FluidRules.FluidOf(inv.GetSlot(AtHand(s, vessel))));

            Assert.IsTrue(inv.TryAdd("water_dish", 1));
            Assert.IsTrue(s.PlaceFromItem(Own(s, "water_dish"), s.Player.Position + new Vec3(-1.5f, 0f, 1f), 0f, new PlacementProbe(), out Structure dish).Ok);
            Assert.IsTrue(s.FillWaterDish(dish.Id).Ok);
            Assert.AreEqual(300, dish.SourceState.FluidMl);
            Assert.AreEqual(0, FluidRules.Contents(inv.GetSlot(AtHand(s, vessel))));

            Pack(s, "water_bottle", 1);
            string filler = s.Content.Items.All.First(d => d.MaxStack == 1 && d.Weight <= 0.1f && d.Container == null && !d.HasDurability).Id;
            for (int i = 0; i < inv.SlotCount; i++) if (inv.GetSlot(i).IsEmpty) inv.SetSlotRaw(i, new ItemStack(filler, 1));
            Assert.IsFalse(s.FillWaterDish(dish.Id).Ok, "no room for the empty bottle");
            Assert.AreEqual(1, InBag(s, "water_bottle"));
            Assert.AreEqual(300, dish.SourceState.FluidMl);
            LimitHolds(s);
        }

        // ------------------------------------------------------------------ wounds

        [Test]
        public void ADressingInTheBag_TreatsAWound_WhereItLies()
        {
            GameSession s = Session(("bandage", 2));
            Wound cut = WoundRules.Inflict(s.Player.Vitals, WoundKind.Cut, "left forearm");
            int slot = AtHand(s, "bandage");
            Assert.GreaterOrEqual(slot, s.Player.Inventory.SlotCount);
            Assert.AreEqual(0, s.WoundFor(slot));
            OpResult r = s.TreatWound(0, slot);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsTrue(cut.Dressed);
            Assert.AreEqual(1, InBag(s, "bandage"));
            LimitHolds(s);
        }

        [TestCase("suture_needle", "suture_needle_holder")]
        [TestCase("suture_needle_holder", "suture_needle")]
        public void NeedleAndHolderInTheBag_StitchAGash_InEitherOrder_AndWithEither(string first, string second)
        {
            foreach (string with in new[] { first, second })
            {
                GameSession s = Session((first, 1), (second, 1));
                Wound deep = WoundRules.Inflict(s.Player.Vitals, WoundKind.Deep, "right forearm");
                int wear = s.Player.Inventory.GetSlot(AtHand(s, "suture_needle_holder")).Durability;
                OpResult r = s.TreatWound(0, AtHand(s, with));
                Assert.IsTrue(r.Ok, with + ": " + r.Message);
                Assert.IsTrue(deep.Stitched);
                Assert.AreEqual(0, InBag(s, "suture_needle"));
                Assert.AreEqual(1, InBag(s, "suture_needle_holder"));
                Assert.Less(s.Player.Inventory.GetSlot(AtHand(s, "suture_needle_holder")).Durability, wear, "used with " + with);
            }
        }

        // ------------------------------------------------------------------ fuel and vehicles

        [Test]
        public void Refueling_TakesASealedCanOutOfTheBag_AndTheRestGoesIntoTheJerrycanThere()
        {
            GameSession s = Session((VehicleRules.FuelItem, 1), (FuelRules.JerrycanEmpty, 1));
            VehicleState atv = Car(s, "vehicle:dawson_atv");
            VehicleDefinition def = s.Vehicles.Def(atv);
            float room = def.FuelCapacity - atv.Fuel;
            OpResult r = s.Vehicles.Refuel(atv.Id);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(def.FuelCapacity, atv.Fuel, 0.11f);
            Assert.AreEqual(0, InBag(s, VehicleRules.FuelItem));
            Assert.AreEqual(VehicleRules.LitresPerCan - room, FuelRules.CanLitres(s.Player.Inventory.GetSlot(AtHand(s, FuelRules.Jerrycan))), 0.11f);
            LimitHolds(s);
        }

        [Test]
        public void PouringFromAJerrycanInTheBag_StopsWhenTheBagComesOff_WithNoFuelLost()
        {
            GameSession s = Session();
            Assert.IsTrue(s.Player.Inventory.TryAdd(FuelRules.Jerrycan, 1, FuelRules.CanCapacityDl(s.Content.Items)));
            Assert.IsTrue(s.PutInWornBag(Own(s, FuelRules.Jerrycan)).Ok);
            VehicleState car = Car(s, "vehicle:millbrook_sedan");
            car.Fuel = 0f;
            ItemStack Can() => s.Player.Inventory.GetSlot(AtHand(s, FuelRules.Jerrycan));
            float all = FuelRules.CanLitres(Can());
            OpResult r = s.Fuel.Start(FuelEnd.Can(AtHand(s, FuelRules.Jerrycan)), FuelEnd.Vehicle(car.Id));
            Assert.IsTrue(r.Ok, r.Message);
            for (int i = 0; i < 10; i++) s.Fuel.Tick(0.5);
            Assert.Greater(car.Fuel, 0.5f);
            Assert.IsTrue(s.Fuel.Active);
            Assert.AreEqual(all, car.Fuel + FuelRules.CanLitres(Can()), 0.01f, "what the car has the can lost");
            LimitHolds(s);

            Assert.IsTrue(s.TakeOff(WornBags.Index(s.Player.Worn, s.Content.Items)).Ok);
            float inCar = car.Fuel;
            for (int i = 0; i < 4; i++) s.Fuel.Tick(0.5);
            Assert.IsFalse(s.Fuel.Active, "the can is out of reach");
            Assert.AreEqual(inCar, car.Fuel);
            ItemStack left = BagRules.Contents(s.Player.Inventory.GetSlot(Own(s, Frame))).Single();
            Assert.AreEqual(all, car.Fuel + FuelRules.CanLitres(left), 0.01f);
        }

        [Test]
        public void APartAndItsToolsInTheBag_GoOnTheCar()
        {
            GameSession s = Session(("screwdriver", 1), ("lightbar", 1), ("tire_pump", 1));
            VehicleState car = Car(s, "vehicle:millbrook_sedan");
            OpResult r = s.Vehicles.FitPart(car.Id, AtHand(s, "lightbar"));
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(0, InBag(s, "lightbar"));
            Assert.AreEqual(1, InBag(s, "screwdriver"));
            car.Tyres = 30f;
            Assert.IsTrue(s.Vehicles.PumpTyres(car.Id).Ok);
            Assert.AreEqual(50f, car.Tyres, 1e-3f);
        }

        [Test]
        public void MachinesTakeTheirMaterialsAndFuelOutOfTheBag()
        {
            GameSession s = Session(("iron_ore", 6), ("wood", 5));
            s.World.Tech.Unlocked.Add("metalworking");
            Structure furnace = TestSupport.Build(s.World, "furnace", s.Player.Position + new Vec3(-2f, 0f, 0f));
            Assert.IsTrue(s.Transfer(s.Player.Inventory.Id, AtHand(s, "iron_ore"), furnace.Machine.Input.Id, 4).Ok);
            Assert.IsTrue(s.Transfer(s.Player.Inventory.Id, AtHand(s, "wood"), furnace.Machine.Fuel.Id, 5).Ok);
            Assert.AreEqual(4, furnace.Machine.Input.Count("iron_ore"));
            Assert.AreEqual(5, furnace.Machine.Fuel.Count("wood"));
            Assert.AreEqual(2, InBag(s, "iron_ore"));
            Assert.AreEqual(0, InBag(s, "wood"));
            LimitHolds(s);
        }
    }
}
