using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Farming;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    public class FarmingTests
    {
        private static GameSession Farm(out Structure plot)
        {
            GameSession s = TestSupport.NewSession(8080);
            s.Threats.SpawningEnabled = false;
            s.World.Tech.Unlocked.Add("agriculture");
            plot = TestSupport.Build(s.World, "planter_bed", new Vec3(s.Player.Position.X + 2, s.Player.Position.Y, s.Player.Position.Z));
            return s;
        }

        [Test]
        public void SeedsUnlockAgriculture()
        {
            GameSession s = TestSupport.NewSession(8081);
            Assert.IsFalse(s.World.Tech.IsUnlocked("agriculture"));
            s.Player.Inventory.TryAdd("seed_potato", 1);
            TestSupport.Run(s, 0.5);
            Assert.IsTrue(s.World.Tech.IsUnlocked("agriculture"));
        }

        [Test]
        public void Crop_GrowsOnlyWhileWatered_ThenHarvests()
        {
            GameSession s = Farm(out Structure plot);
            s.Player.Inventory.TryAdd("seed_potato", 2);
            s.Player.Inventory.TryAdd("water_bottle", 1);
            Assert.IsTrue(s.PlantCrop(plot.Id).Ok);
            Assert.AreEqual("occupied", s.PlantCrop(plot.Id).Code);
            TestSupport.Run(s, 60, 0.25);
            Assert.AreEqual(0f, plot.Crop.Growth, 1e-5, "dry soil: no growth");
            Assert.IsTrue(s.WaterCrop(plot.Id).Ok);
            Assert.AreEqual(1, s.Player.Inventory.Count("empty_bottle"), "the bottle comes back");
            TestSupport.Run(s, 120, 0.25);
            Assert.Greater(plot.Crop.Growth, 0.1f);
            Assert.AreEqual("not_ready", s.HarvestCrop(plot.Id).Code);
            plot.Crop.Growth = 1f;
            Assert.IsTrue(s.HarvestCrop(plot.Id).Ok);
            Assert.GreaterOrEqual(s.Player.Inventory.Count("potato"), 3);
            Assert.IsFalse(plot.Crop.Planted);
        }

        [Test]
        public void PoweredPump_IrrigatesNearbyPlots()
        {
            GameSession s = Farm(out Structure plot);
            s.World.Tech.Unlocked.Add("electricity");
            s.World.Tech.Unlocked.Add("water_works");
            Vec3 p = plot.Position;
            Structure gen = TestSupport.Build(s.World, "generator", new Vec3(p.X + 4, p.Y, p.Z));
            Structure pump = TestSupport.Build(s.World, "water_pump", new Vec3(p.X + 6, p.Y, p.Z));
            gen.Generator.Fuel.TryAdd("fuel_can", 1);
            pump.Machine.Input.TryAdd("empty_bottle", 5);
            s.Player.Inventory.TryAdd("seed_potato", 1);
            Assert.IsTrue(s.PlantCrop(plot.Id).Ok);
            TestSupport.Run(s, 30, 0.25);
            Assert.IsTrue(plot.Crop.Irrigated);
            Assert.Greater(plot.Crop.Growth, 0f);
        }

        [Test]
        public void GrassCuttings_MulchAPlot_ItsSoilDriesAtHalfThePace_UntilTheHarvest_AndTheBagComesBack()
        {
            GameSession s = Farm(out Structure plot);
            Structure bare = TestSupport.Build(s.World, "planter_bed", plot.Position + new Vec3(0f, 0f, 2.5f));
            Inventory bag = s.Player.Inventory;
            bag.TryAdd("seed_potato", 2);
            bag.TryAdd("grass_bag", 2);
            Assert.IsTrue(s.PlantCrop(plot.Id).Ok);
            Assert.IsTrue(s.PlantCrop(bare.Id).Ok);
            OpResult mulched = s.TreatCrop(plot.Id, "grass_bag");
            Assert.IsTrue(mulched.Ok, mulched.Message);
            Assert.IsTrue(plot.Crop.Mulched);
            Assert.AreEqual(1, bag.Count("garbagebag"), "the rubbish bag comes back");
            Assert.AreEqual("mulched", s.TreatCrop(plot.Id, "grass_bag").Code, "one layer is enough");

            plot.Crop.Water = bare.Crop.Water = 100f;
            s.Farming.Tick(20.0);
            float dryMulched = 100f - plot.Crop.Water, dryBare = 100f - bare.Crop.Water;
            Assert.Greater(dryBare, 0f);
            Assert.AreEqual(dryBare * FarmingSystem.MulchedDrying, dryMulched, 1e-3f, "mulched soil dries at half the pace");

            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "m", 0), TestSupport.Content, null);
            Assert.IsTrue(loaded.Structures[plot.Id].Crop.Mulched, "the mulch is saved");

            plot.Crop.Growth = 1f;
            Assert.IsTrue(s.HarvestCrop(plot.Id).Ok);
            Assert.IsFalse(plot.Crop.Mulched, "the mulch lasts until the harvest");
            Assert.IsTrue(TestSupport.Content.Recipes.ContainsKey("bag_grass_cuttings"), "cut grass is bagged with a rake");
        }

        [Test]
        public void PetFood_FeedsAPerson_TheTinNeedsOpening_AndDryFoodMakesThirsty()
        {
            GameSession s = TestSupport.NewSession(8082);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            bag.TryAdd("dogfood", 1);
            s.Player.Vitals.Hunger = 20f;
            int tin = Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).ItemId == "dogfood");
            OpResult shut = s.UseItem(tin);
            Assert.IsFalse(shut.Ok, "a sealed tin needs something to open it");
            bag.TryAdd("tin_opener", 1);
            OpResult ate = s.UseItem(tin);
            Assert.IsTrue(ate.Ok, ate.Message);
            Assert.Greater(s.Player.Vitals.Hunger, 20f);
            Assert.AreEqual(1, bag.Count("tin_can"), "the empty tin is kept");

            bag.TryAdd("dog_food_bag", 1);
            s.Player.Vitals.Hunger = 20f;
            float thirst = s.Player.Vitals.Thirst = 80f;
            int dry = Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).ItemId == "dog_food_bag");
            Assert.IsTrue(s.UseItem(dry).Ok);
            Assert.Greater(s.Player.Vitals.Hunger, 60f);
            Assert.Less(s.Player.Vitals.Thirst, thirst, "dry kibble leaves a person thirsty");
            foreach (string id in new[] { "dogfood", "cat_treats", "cat_food_bag", "dog_food_bag" })
                Assert.AreEqual(0f, TestSupport.Content.Items.Get(id).Food.FreshHours, id + " does not spoil");
        }

        [Test]
        public void CropState_SurvivesSaveLoad()
        {
            GameSession s = Farm(out Structure plot);
            s.Player.Inventory.TryAdd("seed_potato", 1);
            s.PlantCrop(plot.Id);
            plot.Crop.Water = 55f;
            plot.Crop.Growth = 0.42f;
            WorldState l = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "f", 0), TestSupport.Content, null);
            CropState c = l.Structures[plot.Id].Crop;
            Assert.AreEqual("seed_potato", c.SeedId);
            Assert.AreEqual(0.42f, c.Growth, 1e-5);
            Assert.AreEqual(55f, c.Water, 1e-5);
        }
    }
}

namespace Afterfall.Tests
{
    public class FarmJobTests
    {
        [Test]
        public void Colonist_PlantsWatersAndHarvests_FromStorage()
        {
            GameSession s = TestSupport.NewSession(9090);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 0.1);
            s.World.Tech.Unlocked.Add("agriculture");
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z));
            Structure crate = TestSupport.Build(s.World, "storage_crate", new Vec3(p.X + 3, p.Y, p.Z));
            Structure plot = TestSupport.Build(s.World, "planter_bed", new Vec3(p.X + 6, p.Y, p.Z + 4));
            crate.Storage.TryAdd("seed_potato", 2);
            crate.Storage.TryAdd("water_bottle", 2);
            Afterfall.Domain.Colony.ColonistState c = s.World.Colonists.Values.First();
            c.Position = p;
            Assert.IsTrue(s.Recruit(c.Id).Ok);

            var jobs = new System.Collections.Generic.HashSet<string>();
            void Work()
            {
                for (int i = 0; i < 40; i++)
                {
                    TestSupport.Run(s, 1, 0.1);
                    foreach (Afterfall.Domain.Colony.Job j in s.World.Jobs.Values) jobs.Add(j.Description);
                }
            }
            Work();
            Assert.IsTrue(plot.Crop.Planted, "planted with a seed from storage");
            Assert.Greater(plot.Crop.Water, 50f, "watered with a stored water bottle");
            Assert.AreEqual(1, crate.Storage.Count("seed_potato"));

            plot.Crop.Growth = 1f;
            Work();
            Assert.GreaterOrEqual(crate.Storage.Count("potato"), 3, "the harvest was carried into storage");
            Assert.Less(plot.Crop.Growth, 0.5f, "the ripe crop was harvested");
            Assert.IsTrue(plot.Crop.Planted, "and the bed was replanted with returned seed");
            CollectionAssert.IsSubsetOf(new[] { "Plant seed potatoes in the planter bed", "Water the planter bed", "Harvest the planter bed" }, jobs, "what the list of jobs says");
        }
    }
}
