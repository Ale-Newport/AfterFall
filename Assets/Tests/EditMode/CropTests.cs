using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Farming;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Crops beyond seed potatoes (docs/items/ITEM_SYSTEM.md, "Farming"): any seed grows the crop it names, fertiliser
    /// speeds it up, a spray adds to the harvest, grain needs a scythe for all of it, and a tilled plot is broken with a
    /// hoe or spade instead of being built from materials.
    /// </summary>
    public class CropTests
    {
        private static GameSession Farm(out Structure bed)
        {
            GameSession s = TestSupport.NewSession(8181);
            s.Threats.SpawningEnabled = false;
            s.World.Tech.Unlocked.Add("agriculture");
            bed = TestSupport.Build(s.World, "planter_bed", new Vec3(s.Player.Position.X + 2, s.Player.Position.Y, s.Player.Position.Z));
            bed.Crop.Water = 100f;
            return s;
        }

        [Test]
        public void EverySeedInTheCatalogue_NamesACropThatExists()
        {
            var seeds = TestSupport.Content.Items.All.Where(d => d.Seed != null).ToList();
            Assert.Greater(seeds.Count, 50, "the catalogue's seeds have crops");
            foreach (ItemDefinition d in seeds)
            {
                Assert.IsTrue(TestSupport.Content.Items.Contains(d.Seed.Crop), $"{d.Id} grows {d.Seed.Crop}");
                Assert.Greater(d.Seed.GrowSeconds, 0f);
            }
        }

        [Test]
        public void WhatStandsInTheField_IsThePlant_AndNotWhatIsCutFromIt()
        {
            GameSession s = Farm(out Structure bed);
            FarmSpec spec = s.Content.Building("planter_bed").Farm;
            foreach ((string seed, string plant) in new[] { ("wheat_seed", "Wheat"), ("barley_seed", "Barley"), ("rye_seed", "Rye"), ("hemp_seed", "Hemp"), ("sunflower_seeds", "Sunflowers"), ("tobacco_seed", "Tobacco"), ("mint_seed", "Mint"), ("cabbage_seed", "Cabbage") })
                Assert.AreEqual(plant, s.Farming.Plan(seed, spec).Plant, seed);
            Assert.AreEqual(s.Content.Items.NameOf(spec.CropItem), s.Farming.Plan(spec.SeedItem, spec).Plant);
            foreach (ItemDefinition d in s.Content.Items.All.Where(d => d.Seed != null))
                foreach (string cut in new[] { "Sheaf", "Bundle", "Head", "Leaves" })
                    Assert.IsFalse(s.Farming.Plan(d.Id, spec).Plant.Split(' ').Contains(cut), d.Id);
            string said = "";
            s.Events.Subscribe<Notification>(n => said += n.Message + " ");
            s.Player.Inventory.TryAdd("wheat_seed", 1);
            Assert.IsTrue(s.PlantCrop(bed.Id, "wheat_seed").Ok);
            bed.Crop.Growth = 0.9999f;
            s.Farming.Tick(5.0);
            StringAssert.Contains("Wheat ready to harvest.", said);
        }

        [Test]
        public void ACabbageSeed_GrowsAtItsOwnPace_IntoCabbages()
        {
            GameSession s = Farm(out Structure bed);
            ItemDefinition seed = s.Content.Items.Get("cabbage_seed");
            s.Player.Inventory.TryAdd("cabbage_seed", 1);
            s.Player.Inventory.TryAdd("seed_potato", 1);
            Assert.IsTrue(s.PlantCrop(bed.Id, "cabbage_seed").Ok);
            Assert.AreEqual("cabbage_seed", bed.Crop.SeedId);
            Assert.AreEqual(1, s.Player.Inventory.Count("seed_potato"), "the chosen seed was planted, not the bed's own");
            s.Farming.Tick(60.0);
            Assert.AreEqual(60f / seed.Seed.GrowSeconds, bed.Crop.Growth, 1e-4, "the seed's own growing time");
            bed.Crop.Growth = 1f;
            Assert.IsTrue(s.HarvestCrop(bed.Id).Ok);
            Assert.GreaterOrEqual(s.Player.Inventory.Count("cabbage"), seed.Seed.YieldMin);
            Assert.AreEqual(0, s.Player.Inventory.Count("potato"));
            Assert.AreEqual("cabbage_seed", bed.Crop.LastSeedId);
        }

        [Test]
        public void E_PlantsWhatGrewLast_ThenTheBedsOwnSeed_ThenAnySeed()
        {
            GameSession s = Farm(out Structure bed);
            Inventory inv = s.Player.Inventory;
            inv.TryAdd("carrot_seed", 2);
            Assert.AreEqual("carrot_seed", s.Farming.SeedToPlant(bed, inv), "any seed when the bed's own is missing");
            inv.TryAdd("seed_potato", 1);
            Assert.AreEqual("seed_potato", s.Farming.SeedToPlant(bed, inv), "the bed's own seed first");
            bed.Crop.LastSeedId = "carrot_seed";
            Assert.AreEqual("carrot_seed", s.Farming.SeedToPlant(bed, inv), "what grew here last first of all");
            inv.ClearAll();
            inv.TryAdd("planks", 2);
            OpResult r = s.PlantCrop(bed.Id);
            Assert.AreEqual("no_seed", r.Code);
            Assert.AreEqual("not_seed", s.PlantCrop(bed.Id, "planks").Code);
        }

        [Test]
        public void Fertiliser_SpeedsGrowth_AndSpray_AddsToTheHarvest_UntilTheHarvest()
        {
            GameSession s = Farm(out Structure bed);
            Inventory inv = s.Player.Inventory;
            inv.TryAdd("seed_potato", 1);
            inv.TryAdd("dung_cow", 1);
            inv.TryAdd("gardening_spray_aphids", 1);
            Assert.AreEqual("empty", s.TreatCrop(bed.Id, "gardening_spray_aphids").Code, "nothing to spray yet");
            Assert.IsTrue(s.TreatCrop(bed.Id, "dung_cow").Ok, "manure goes on bare soil");
            Assert.AreEqual(0, inv.Count("dung_cow"));
            Assert.IsTrue(s.PlantCrop(bed.Id).Ok);
            Assert.IsTrue(s.TreatCrop(bed.Id, "gardening_spray_aphids").Ok);
            Assert.AreEqual(1, inv.Count("gardening_spray_aphids"), "a sprayer with uses left is kept");
            Assert.AreEqual("protected", s.TreatCrop(bed.Id, "gardening_spray_aphids").Code);

            float grow = s.Content.Building("planter_bed").Farm.GrowSeconds;
            s.Farming.Tick(60.0);
            Assert.AreEqual(60f * FarmingSystem.FertileGrowth / grow, bed.Crop.Growth, 1e-4);

            bed.Crop.Growth = 1f;
            inv.ClearAll();
            Assert.IsTrue(s.HarvestCrop(bed.Id).Ok);
            Assert.GreaterOrEqual(inv.Count("potato"), s.Content.Building("planter_bed").Farm.YieldMin + 1, "the sprayed crop gives one more");
            Assert.IsFalse(bed.Crop.Fertilized || bed.Crop.Protected, "the treatment lasts until the harvest");
        }

        [Test]
        public void ASprayer_EmptiesAfterItsUses_AndIsLeftEmpty()
        {
            GameSession s = Farm(out Structure bed);
            Inventory inv = s.Player.Inventory;
            ItemDefinition spray = s.Content.Items.Get("gardening_spray_milk");
            inv.TryAdd("gardening_spray_milk", 1);
            for (int i = 0; i < spray.Garden.Uses; i++)
            {
                bed.Crop.SeedId = "seed_potato";
                bed.Crop.Protected = false;
                Assert.IsTrue(s.TreatCrop(bed.Id, "gardening_spray_milk").Ok, $"use {i + 1}");
            }
            Assert.AreEqual(0, inv.Count("gardening_spray_milk"));
            Assert.AreEqual(1, inv.Count(spray.Garden.Empty), "the empty sprayer is kept to refill");
        }

        [Test]
        public void Grain_ReapedWithAScythe_GivesTheFullHarvest_ByHandOnlyHalf()
        {
            GameSession s = Farm(out Structure bed);
            Inventory inv = s.Player.Inventory;
            ItemDefinition wheat = s.Content.Items.Get("wheat_seed");
            Assert.IsTrue(wheat.Seed.Reap);
            int byHand = 0, withScythe = 0;
            for (int round = 0; round < 8; round++)
            {
                inv.ClearAll();
                bed.Crop.SeedId = "wheat_seed";
                bed.Crop.Growth = 1f;
                Assert.IsTrue(s.HarvestCrop(bed.Id).Ok);
                byHand += inv.Count("wheat_sheaf");
                inv.ClearAll();
                inv.TryAdd("scythe", 1);
                int durability = inv.GetSlot(0).Durability;
                bed.Crop.SeedId = "wheat_seed";
                bed.Crop.Growth = 1f;
                OpResult r = s.HarvestCrop(bed.Id);
                Assert.IsTrue(r.Ok && r.Message.Contains("Scythe"), r.Message);
                Assert.Less(inv.GetSlot(0).Durability, durability, "the scythe is worn by the work");
                withScythe += inv.Count("wheat_sheaf");
            }
            Assert.GreaterOrEqual(withScythe, 8 * wheat.Seed.YieldMin);
            Assert.LessOrEqual(byHand, 8 * ((wheat.Seed.YieldMax + 1) / 2));
            Assert.Greater(withScythe, byHand);
        }

        [Test]
        public void ATilledPlot_NeedsAHoeOrSpade_CostsNoMaterials_AndWearsTheTool()
        {
            GameSession s = Farm(out _);
            Inventory inv = s.Player.Inventory;
            inv.ClearAll();
            Vec3 at = s.Player.Position + new Vec3(0f, 0f, 2f);
            OpResult refused = s.PlaceBlueprint("tilled_plot", at, 0f, new PlacementProbe { Distance = 2f }, out _);
            Assert.IsFalse(refused.Ok);
            StringAssert.Contains("hoe", refused.Message);

            inv.TryAdd("garden_hoe", 1);
            int durability = inv.GetSlot(0).Durability;
            Assert.IsTrue(s.PlaceBlueprint("tilled_plot", at, 0f, new PlacementProbe { Distance = 2f }, out Structure plot).Ok);
            inv.ClearAll();
            Assert.AreEqual("no_tool", s.BuildStep(plot.Id, 0.5f).Code, "the hoe is needed for the work too");
            inv.TryAdd("garden_hoe", 1);
            for (int i = 0; i < 40 && !plot.IsComplete; i++) Assert.IsTrue(s.BuildStep(plot.Id, 0.5f).Ok);
            Assert.IsTrue(plot.IsComplete);
            Assert.IsNotNull(plot.Crop);
            Assert.Less(inv.GetSlot(0).Durability, durability);

            inv.TryAdd("tomato_seed", 1);
            plot.Crop.Water = 100f;
            Assert.IsTrue(s.PlantCrop(plot.Id).Ok, "a tilled plot takes any seed");
            Assert.AreEqual("tomato_seed", plot.Crop.SeedId);
        }

        [Test]
        public void Colonists_LeaveTilling_ToTheSurvivor_AndReplantWhatGrewLast()
        {
            GameSession s = TestSupport.NewSession(9191);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 0.1);
            s.World.Tech.Unlocked.Add("agriculture");
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z));
            Structure crate = TestSupport.Build(s.World, "storage_crate", new Vec3(p.X + 3, p.Y, p.Z));
            Structure bed = TestSupport.Build(s.World, "planter_bed", new Vec3(p.X + 6, p.Y, p.Z + 4));
            bed.Crop.LastSeedId = "lettuce_seed";
            bed.Crop.Water = 100f;
            crate.Storage.TryAdd("seed_potato", 2);
            crate.Storage.TryAdd("lettuce_seed", 2);
            Assert.IsTrue(s.Construction.PlaceBlueprint("tilled_plot", new Vec3(p.X + 8, p.Y, p.Z - 4), 0f, new PlacementProbe(), null, out Structure field).Ok);
            Afterfall.Domain.Colony.ColonistState c = s.World.Colonists.Values.First();
            c.Position = p;
            Assert.IsTrue(s.Recruit(c.Id).Ok);

            TestSupport.Run(s, 40, 0.1);
            Assert.AreEqual("lettuce_seed", bed.Crop.SeedId, "the colonist replanted lettuce, not the bed's own seed potatoes");
            Assert.IsFalse(field.IsComplete, "nobody broke the ground without a hoe");
            Assert.IsFalse(s.World.Jobs.Values.Any(j => j.TargetStructure == field.Id), "no job was made for it");
        }

        [Test]
        public void NewCropState_SurvivesSaveLoad()
        {
            GameSession s = Farm(out Structure bed);
            s.Player.Inventory.TryAdd("pumpkin_seed", 1);
            s.Player.Inventory.TryAdd("compost_bag", 1);
            Assert.IsTrue(s.TreatCrop(bed.Id, "compost_bag").Ok);
            Assert.IsTrue(s.PlantCrop(bed.Id).Ok);
            bed.Crop.Protected = true;
            WorldState l = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "f", 0), TestSupport.Content, null);
            CropState c = l.Structures[bed.Id].Crop;
            Assert.AreEqual("pumpkin_seed", c.SeedId);
            Assert.AreEqual("pumpkin_seed", c.LastSeedId);
            Assert.IsTrue(c.Fertilized);
            Assert.IsTrue(c.Protected);
            Inventory back = l.FindInventory(s.Player.Inventory.Id);
            int slot = -1;
            for (int i = 0; i < back.SlotCount; i++) if (back.GetSlot(i).ItemId == "compost_bag") slot = i;
            Assert.GreaterOrEqual(slot, 0, "the compost bag with uses left is kept");
            Assert.Greater(back.GetSlot(slot).State?.Spent ?? 0f, 0f, "and how much of it is used is saved");
        }
    }
}
