using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Livestock: sheep graze on the farms of every world; a leash leads one home and, let go at the settlement, it is kept there.
    /// Kept sheep get hungry and thirsty, eat from a feed bag and drink from a water dish set down, grow their fleece and are
    /// sheared for wool; a bow tie makes one a prize. A neglected sheep wanders off. All of it is saved.
    /// </summary>
    public sealed class LivestockTests
    {
        /// <summary>A settlement (a bed, a crate and a colonist who joined) with a sheep grazing out of sight of it.</summary>
        private static GameSession Farm(out Structure crate, out AnimalState sheep, out ColonistState colonist)
        {
            GameSession s = TestSupport.NewSession(5150);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z));
            crate = TestSupport.Build(s.World, "storage_crate", new Vec3(p.X + 3, p.Y, p.Z));
            colonist = s.World.Colonists.Values.First();
            colonist.Position = new Vec3(p.X + 1, p.Y, p.Z + 1);
            Assert.IsTrue(s.Recruit(colonist.Id).Ok);
            sheep = LivestockRules.NewAnimal(s.World, new AnimalSeed { Key = "test:sheep", Position = new Vec3(p.X + 80, p.Y, p.Z), Fleece = 1f });
            return s;
        }

        /// <summary>Puts <paramref name="sheep"/> in the pen by the crate, kept, fed and watered, with the survivor beside it.</summary>
        private static void Keep(GameSession s, Structure crate, AnimalState sheep)
        {
            Vec3 p = crate.Position + new Vec3(1f, 0f, 3f);
            sheep.Position = sheep.Home = sheep.MoveTarget = p;
            sheep.Kept = true;
            sheep.Fed = sheep.Watered = 1f;
            sheep.Activity = AnimalActivity.Grazing;
            sheep.Until = s.World.Clock.ElapsedSeconds + 600.0;
            s.Player.Position = p + new Vec3(1.2f, 0f, 0f);
        }

        private static int Slot(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        private static bool Reason(ColonistState c, string reason) => c.MoraleReasons.Any(m => m.Reason == reason);

        // ------------------------------------------------------------------ the world's flocks

        [Test]
        public void EveryWorldVersion_HasFlocksOnItsFarms_PlacedTheSameForASeed()
        {
            WorldLayout v1 = WorldGenerator.Generate(42, 1), again = WorldGenerator.Generate(42, 1);
            Assert.AreEqual(3, v1.Animals.Count, "Dawson's flock in the valley");
            Assert.IsTrue(v1.Animals.All(a => a.Key.StartsWith("animal:dawson:")));
            for (int i = 0; i < v1.Animals.Count; i++)
            {
                Assert.AreEqual(v1.Animals[i].Key, again.Animals[i].Key);
                Assert.AreEqual(v1.Animals[i].Position.X, again.Animals[i].Position.X, 1e-5);
                Assert.AreEqual(v1.Animals[i].Fleece, again.Animals[i].Fleece, 1e-6);
                Assert.Less(Vec3.DistanceXZ(v1.Animals[i].Position, v1.Poi("farm").Center), 60f, "the sheep graze by the farm");
            }
            Assert.AreNotEqual(v1.Animals[0].Position.X, WorldGenerator.Generate(43, 1).Animals[0].Position.X, "another seed, another spot");

            WorldLayout v2 = WorldGenerator.Generate(42, 2);
            Assert.AreEqual(9, v2.Animals.Count, "Dawson's flock and the two farms of the region");
            foreach (string farm in new[] { "millerfarm", "coldwater" })
                Assert.AreEqual(3, v2.Animals.Count(a => a.Key.StartsWith("animal:" + farm + ":") && Vec3.DistanceXZ(a.Position, v2.Poi(farm).Center) < 60f), farm);

            WorldLayout v3 = WorldGenerator.Generate(42, 3);
            Assert.AreEqual(9, v3.Animals.Count, "the region's flocks in the basin");
            PoiInfo hightor = v3.Poi("hightor");
            Assert.IsNotNull(hightor, "the moor hamlet");
            var flock = new List<AnimalSeed>();
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    flock.AddRange(v3.EnsureChunk(WorldLayout.ChunkOf(hightor.Center.X) + x, WorldLayout.ChunkOf(hightor.Center.Z) + z).Animals);
            Assert.AreEqual(4, flock.Count(a => a.Key.StartsWith("animal:hightor:")), "a flock on the moor at High Tor");
            var keys = v3.Animals.Select(a => a.Key).Concat(flock.Select(a => a.Key)).ToList();
            Assert.AreEqual(keys.Count, keys.Distinct().Count(), "every sheep has its own key");
        }

        [Test]
        public void ANewGame_SeedsTheFlockLast_AndAnOlderSave_GetsItWhenLoaded()
        {
            GameSession s = TestSupport.NewSession(77), twin = TestSupport.NewSession(77);
            List<AnimalState> sheep = s.World.Animals.Values.OrderBy(a => a.Id.Value).ToList();
            Assert.AreEqual(s.World.Layout.Animals.Count, sheep.Count);
            Assert.IsTrue(sheep.All(a => a.Name.Length > 0 && !a.Kept && !a.Led && a.Fleece >= 0.65f));
            long first = sheep[0].Id.Value;
            Assert.IsTrue(s.World.Structures.Keys.All(id => id.Value < first), "fixtures keep the ids they had before livestock");
            Assert.IsTrue(s.World.Colonists.Keys.All(id => id.Value < first));
            CollectionAssert.AreEqual(sheep.Select(a => a.Name), twin.World.Animals.Values.OrderBy(a => a.Id.Value).Select(a => a.Name), "named the same for a seed");

            // A save from before there were animals: loading it brings the same flock, by key.
            var names = sheep.ToDictionary(a => a.SeedKey, a => a.Name);
            s.World.Animals.Clear();
            var warnings = new List<string>();
            WorldState old = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "old", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings, string.Join("\n", warnings));
            Assert.AreEqual(0, old.Animals.Count);
            Assert.AreEqual(names.Count, WorldSeeding.EnsureAnimals(old));
            Assert.AreEqual(0, WorldSeeding.EnsureAnimals(old), "seeded once");
            foreach (AnimalState a in old.Animals.Values) Assert.AreEqual(names[a.SeedKey], a.Name);
        }

        // ------------------------------------------------------------------ the lead

        [Test]
        public void ALeash_LeadsASheepHome_ItFollows_TheLeadSlipsWhenTooFar_AndLetGoAtTheSettlementItIsKept()
        {
            GameSession s = Farm(out Structure crate, out AnimalState sheep, out _);
            AnimalState other = LivestockRules.NewAnimal(s.World, new AnimalSeed { Key = "test:other", Position = sheep.Position + new Vec3(0f, 0f, 2f) });
            Inventory bag = s.Player.Inventory;
            s.Player.Position = sheep.Position + new Vec3(-2f, 0f, 0f);

            OpResult none = s.LeadAnimal(sheep.Id);
            Assert.IsFalse(none.Ok);
            StringAssert.Contains("leash", none.Message);
            bag.TryAdd("leash", 1);
            Assert.IsTrue(s.LeadAnimal(sheep.Id).Ok);
            Assert.IsTrue(sheep.Led);
            Assert.AreEqual("leash", sheep.Leash);
            Assert.AreEqual(0, bag.Count("leash"), "the leash is on the sheep");
            Assert.AreEqual("hands_full", s.LeadAnimal(other.Id).Code, "one sheep on the lead at a time");

            // Walked home at a walking pace, it keeps up.
            for (int i = 0; i < 15; i++)
            {
                s.Player.Position += new Vec3(-1f, 0f, 0f);
                TestSupport.Run(s, 0.5, 0.1);
            }
            Assert.IsTrue(sheep.Led);
            Assert.Less(Vec3.DistanceXZ(sheep.Position, s.Player.Position), 4f, "it follows on the lead");
            Assert.AreEqual(AnimalActivity.Following, sheep.Activity);

            // Too far ahead (a sprint, a teleport) and the lead slips: the leash trails from the collar, the sheep grazes there.
            s.Player.Position += new Vec3(-30f, 0f, 0f);
            TestSupport.Run(s, 0.5, 0.1);
            Assert.IsFalse(sheep.Led);
            Assert.IsFalse(sheep.Kept, "a slipped sheep is nobody's");
            Assert.AreEqual("leash", sheep.Leash, "the leash trails from it");
            s.Player.Position = sheep.Position + new Vec3(-2f, 0f, 0f);
            Assert.IsTrue(s.LeadAnimal(sheep.Id).Ok, "the trailing leash is taken up again, with none in the backpack");

            // Let go out in the world it grazes there; let go at the settlement it is the settlement's.
            Assert.IsTrue(s.LetAnimalGo(sheep.Id).Ok);
            Assert.IsFalse(sheep.Kept);
            Assert.AreEqual(1, bag.Count("leash"), "the leash comes back");
            Assert.IsTrue(s.LeadAnimal(sheep.Id).Ok);
            Vec3 pen = crate.Position + new Vec3(0f, 0f, 4f);
            while (Vec3.DistanceXZ(s.Player.Position, pen) > 1f)
            {
                Vec3 d = pen - s.Player.Position;
                float len = Vec3.DistanceXZ(pen, s.Player.Position);
                s.Player.Position += new Vec3(d.X / len, 0f, d.Z / len) * System.Math.Min(1f, len);
                TestSupport.Run(s, 0.5, 0.1);
                Assert.IsTrue(sheep.Led, "the lead held all the way home");
            }
            TestSupport.Run(s, 2.0, 0.1);
            OpResult home = s.LetAnimalGo(sheep.Id);
            Assert.IsTrue(home.Ok, home.Message);
            Assert.IsTrue(sheep.Kept);
            Assert.AreEqual("", sheep.Leash);
            Assert.AreEqual(1, bag.Count("leash"));
            Assert.Less(Vec3.DistanceXZ(sheep.Home, crate.Position), FurnitureRules.Reach);
        }

        [Test]
        public void TheLead_SlipsWhenTheSurvivorDrivesOff()
        {
            GameSession s = Farm(out _, out AnimalState sheep, out _);
            s.Player.Inventory.TryAdd("leash", 1);
            s.Player.Position = sheep.Position + new Vec3(-2f, 0f, 0f);
            Assert.IsTrue(s.LeadAnimal(sheep.Id).Ok);
            s.Player.VehicleId = new EntityId(999999);
            TestSupport.Run(s, 0.5, 0.1);
            s.Player.VehicleId = EntityId.None;
            Assert.IsFalse(sheep.Led);
            Assert.AreEqual("leash", sheep.Leash);
        }

        // ------------------------------------------------------------------ feed and water

        [Test]
        public void AKeptSheep_GetsHungryAndThirsty_EatsFromTheFeedBag_DrinksFromTheDish_AndWhatIsLeftPacksUp()
        {
            GameSession s = Farm(out Structure crate, out AnimalState sheep, out _);
            Keep(s, crate, sheep);
            Inventory bag = s.Player.Inventory;

            // An hour kept: a sixteenth hungrier and a tenth thirstier.
            sheep.Until = s.World.Clock.ElapsedSeconds + 1e6;
            TestSupport.Run(s, s.World.Clock.SecondsPerGameHour, 0.25);
            Assert.AreEqual(1f - 1f / LivestockRules.HungerHours, sheep.Fed, 0.01f);
            Assert.AreEqual(1f - 1f / LivestockRules.ThirstHours, sheep.Watered, 0.01f);

            bag.TryAdd("animal_feed_bag", 1);
            Assert.IsTrue(s.PlaceFromItem(Slot(bag, "animal_feed_bag"), sheep.Position + new Vec3(-3f, 0f, 1f), 0f, new PlacementProbe(), out Structure feeder).Ok);
            Assert.AreEqual(LivestockRules.Feeder, feeder.DefId);
            Assert.AreEqual(12, LivestockRules.Left(s.Content, feeder));
            bag.TryAdd("water_dish", 1);
            Assert.IsTrue(s.PlaceFromItem(Slot(bag, "water_dish"), sheep.Position + new Vec3(-1f, 0f, -2f), 0f, new PlacementProbe(), out Structure dish).Ok);
            Assert.AreEqual(0, LivestockRules.Left(s.Content, dish), "set down empty");
            s.Player.Position = dish.Position + new Vec3(1f, 0f, 0f);
            Assert.IsFalse(s.FillWaterDish(dish.Id).Ok, "no water carried");
            bag.TryAdd(LivestockRules.BottledWater, 2);
            Assert.IsTrue(s.FillWaterDish(dish.Id).Ok);
            Assert.AreEqual(LivestockRules.BottleMl, LivestockRules.Left(s.Content, dish));
            Assert.AreEqual(1, bag.Count(LivestockRules.EmptyBottle), "the bottle is poured out");
            Assert.IsTrue(s.FillWaterDish(dish.Id).Ok);
            Assert.AreEqual(2 * LivestockRules.BottleMl, LivestockRules.Left(s.Content, dish));

            // Hungry, it walks to the feed bag and eats its fill.
            sheep.Fed = 0.3f;
            sheep.Until = 0.0;
            TestSupport.Run(s, 20.0, 0.1);
            Assert.Greater(sheep.Fed, 0.95f, "it ate");
            Assert.AreEqual(11, LivestockRules.Left(s.Content, feeder), "a feed from the bag (eaten at the bag, then back to grazing)");

            // Thirsty, it drinks from the dish.
            sheep.Watered = 0.3f;
            sheep.Until = 0.0;
            TestSupport.Run(s, 20.0, 0.1);
            Assert.Greater(sheep.Watered, 0.95f, "it drank");
            Assert.AreEqual(2 * LivestockRules.BottleMl - LivestockRules.DrinkMl, LivestockRules.Left(s.Content, dish));

            // Packed up, the bag and the dish come back with what is left in them.
            Assert.IsTrue(s.Construction.PackUp(feeder, bag).Ok);
            ItemStack back = bag.GetSlot(Slot(bag, "animal_feed_bag"));
            Assert.AreEqual(1f / 12f, LightRules.Spent(back), 0.001f);
            Assert.IsTrue(s.Construction.PackUp(dish, bag).Ok);
            Assert.AreEqual(2 * LivestockRules.BottleMl - LivestockRules.DrinkMl, FluidRules.Contents(bag.GetSlot(Slot(bag, "water_dish"))));
        }

        [TestCase(6f)]
        [TestCase(0.1f)]
        public void AtTheFeed_ItStandsWithItsMuzzleOverIt_NotOnIt(float away)
        {
            GameSession s = Farm(out Structure crate, out AnimalState sheep, out _);
            Keep(s, crate, sheep);
            Structure feeder = TestSupport.Build(s.World, LivestockRules.Feeder, sheep.Position + new Vec3(0f, 0f, away));
            feeder.SourceItem = "animal_feed_bag";
            sheep.Fed = 0.3f;
            sheep.Until = 0.0;
            for (int i = 0; i < 200 && !(sheep.Activity == AnimalActivity.Eating && sheep.Until > 0.0); i++) TestSupport.Run(s, 0.1, 0.1);
            Assert.AreEqual(AnimalActivity.Eating, sheep.Activity);
            Assert.AreEqual(LivestockRules.SupplyDistance, Vec3.DistanceXZ(sheep.Position, feeder.Position), 0.21f);
            double yaw = sheep.Yaw * Math.PI / 180.0;
            Vec3 to = (feeder.Position - sheep.Position).Normalized;
            Assert.Greater(Math.Sin(yaw) * to.X + Math.Cos(yaw) * to.Z, 0.95, "it looks at the feed");
        }

        [Test]
        public void TheLastFeed_LeavesNoBag_AndAFullDish_TakesNoMore()
        {
            GameSession s = Farm(out Structure crate, out AnimalState sheep, out _);
            Keep(s, crate, sheep);
            Inventory bag = s.Player.Inventory;
            bag.TryAdd("animal_feed_bag", 1, -1, ItemState.Default.WithSpent(11f / 12f));
            Assert.IsTrue(s.PlaceFromItem(Slot(bag, "animal_feed_bag"), sheep.Position + new Vec3(-2f, 0f, 1f), 0f, new PlacementProbe(), out Structure feeder).Ok);
            Assert.AreEqual(1, LivestockRules.Left(s.Content, feeder));
            var said = new List<string>();
            Assert.IsTrue(LivestockRules.Eat(s.World, s.Content, sheep, feeder, said.Add));
            Assert.IsFalse(s.World.Structures.ContainsKey(feeder.Id), "the empty bag is gone");
            Assert.AreEqual(1, said.Count);

            bag.TryAdd("water_dish", 1, -1, ItemState.Default.WithFluid("water", 1600));
            Assert.IsTrue(s.PlaceFromItem(Slot(bag, "water_dish"), sheep.Position + new Vec3(-1f, 0f, -2f), 0f, new PlacementProbe(), out Structure dish).Ok);
            Assert.AreEqual(1600, LivestockRules.Left(s.Content, dish), "filled before it was set down");
            s.Player.Position = dish.Position + new Vec3(1f, 0f, 0f);
            bag.TryAdd(LivestockRules.BottledWater, 1);
            Assert.IsFalse(s.FillWaterDish(dish.Id).Ok, "full");
        }

        [Test]
        public void ANeglectedSheep_WandersOff_AndAStrayNeedsNothing()
        {
            GameSession s = Farm(out Structure crate, out AnimalState sheep, out _);
            Keep(s, crate, sheep);
            var said = new List<string>();
            s.Events.Subscribe<Afterfall.Domain.Events.Notification>(n => said.Add(n.Message));
            sheep.Fed = 0f;
            sheep.NeglectHours = LivestockRules.NeglectLimitHours - 0.1;
            TestSupport.Run(s, s.World.Clock.SecondsPerGameHour * 0.25, 0.25);
            Assert.IsFalse(sheep.Kept, "a day without food and it is gone");
            Assert.Greater(Vec3.DistanceXZ(sheep.Home, crate.Position), LivestockRules.WanderOffDistance - 10f);
            Assert.IsTrue(said.Any(m => m.Contains(sheep.Name) && m.Contains("wandered off")), string.Join("\n", said));

            // Out in the world it fends for itself.
            sheep.Fed = 0.1f;
            TestSupport.Run(s, 1.0, 0.25);
            Assert.AreEqual(1f, sheep.Fed);
        }

        // ------------------------------------------------------------------ fleece

        [Test]
        public void TheFleece_GrowsBackInThreeDaysKept_AndHalfAsFastOnTheMoor()
        {
            WorldState w = TestSupport.BareWorld(3);
            AnimalState kept = LivestockRules.NewAnimal(w, new AnimalSeed { Key = "k", Position = new Vec3(10, 0, 10), Fleece = 0f });
            AnimalState stray = LivestockRules.NewAnimal(w, new AnimalSeed { Key = "s", Position = new Vec3(20, 0, 10), Fleece = 0f });
            kept.Kept = true;
            float hour = (float)w.Clock.SecondsPerGameHour;
            for (int h = 0; h < 24; h++)
            {
                kept.Fed = kept.Watered = 1f;
                LivestockRules.Step(w, TestSupport.Content, kept, null, h * hour, hour, null);
                LivestockRules.Step(w, TestSupport.Content, stray, null, h * hour, hour, null);
            }
            Assert.AreEqual(1f / 3f, kept.Fleece, 0.01f, "a third of a fleece a day");
            Assert.AreEqual(1f / 6f, stray.Fleece, 0.01f);

            // Hungry or thirsty, it grows none.
            kept.Fed = 0f;
            float was = kept.Fleece;
            LivestockRules.Step(w, TestSupport.Content, kept, null, 0, hour, null);
            Assert.AreEqual(was, kept.Fleece);
        }

        // ------------------------------------------------------------------ shearing

        [Test]
        public void Shears_TakeAGrownFleeceOffAsWool_HandShearsWear_AndElectricOnesRunOnBatteries()
        {
            GameSession s = Farm(out Structure crate, out AnimalState sheep, out _);
            Keep(s, crate, sheep);
            Inventory bag = s.Player.Inventory;

            Assert.AreEqual("You need sheep shears.", s.ShearProblem(sheep.Id));
            foreach (string id in new[] { "sheep_shears", "sheep_shears_forged" })
            {
                bag.ClearAll();
                sheep.Fleece = 1f;
                bag.TryAdd(id, 1);
                int durability = bag.GetSlot(Slot(bag, id)).Durability;
                Assert.AreEqual("", s.ShearProblem(sheep.Id));
                OpResult r = s.ShearAnimal(sheep.Id);
                Assert.IsTrue(r.Ok, r.Message);
                Assert.AreEqual(4, bag.Count("wool"), id + ": four wool from a full fleece");
                Assert.AreEqual(0f, sheep.Fleece);
                Assert.Less(bag.GetSlot(Slot(bag, id)).Durability, durability, id + " wear");
            }

            // A half-grown fleece gives half the wool; a fleece under a quarter grown is too short.
            bag.ClearAll();
            bag.TryAdd("sheep_shears", 1);
            sheep.Fleece = 0.5f;
            Assert.IsTrue(s.ShearAnimal(sheep.Id).Ok);
            Assert.AreEqual(2, bag.Count("wool"));
            sheep.Fleece = 0.2f;
            StringAssert.Contains("too short", s.ShearProblem(sheep.Id));
            Assert.IsFalse(s.ShearAnimal(sheep.Id).Ok);

            // Electric shears shear closer and spend a tenth of their batteries a sheep; flat, they need fresh batteries.
            bag.ClearAll();
            bag.TryAdd("sheep_electric_shears", 1);
            int slot = Slot(bag, "sheep_electric_shears");
            sheep.Fleece = 1f;
            Assert.IsTrue(s.ShearAnimal(sheep.Id).Ok);
            Assert.AreEqual(5, bag.Count("wool"));
            Assert.AreEqual(0.1f, LightRules.Spent(bag.GetSlot(slot)), 0.001f);
            bag.SetSlotRaw(slot, bag.GetSlot(slot).WithState(bag.GetSlot(slot).State.WithSpent(1f)));
            sheep.Fleece = 1f;
            StringAssert.Contains("flat", s.ShearProblem(sheep.Id));
            Assert.IsFalse(s.Refill(slot).Ok, "no batteries carried");
            bag.TryAdd("battery_box", 1);
            Assert.IsTrue(s.Refill(slot).Ok);
            Assert.AreEqual(0, bag.Count("battery_box"));
            Assert.AreEqual(0f, LightRules.Spent(bag.GetSlot(slot)));
            Assert.IsTrue(s.ShearAnimal(sheep.Id).Ok);

            // Shearing is done at the sheep's side.
            sheep.Fleece = 1f;
            s.Player.Position = sheep.Position + new Vec3(10f, 0f, 0f);
            StringAssert.Contains("Walk up", s.ShearProblem(sheep.Id));
        }

        // ------------------------------------------------------------------ a prize animal

        [Test]
        public void KeptSheep_CheerTheColonists_AndOneInABowTieIsAPrize()
        {
            GameSession s = Farm(out Structure crate, out AnimalState sheep, out ColonistState c);
            string animals = ComfortStats.KindOf(LivestockRules.Comforts.Animals).Reason;
            string prize = ComfortStats.KindOf(LivestockRules.Comforts.PrizeAnimal).Reason;
            Inventory bag = s.Player.Inventory;
            bag.TryAdd("animal_bowtie", 2);
            s.Player.Position = sheep.Position + new Vec3(1f, 0f, 0f);
            Assert.AreEqual("stray", s.DressAnimal(sheep.Id, Slot(bag, "animal_bowtie")).Code, "a stray will not be dressed");
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsFalse(Reason(c, animals), "a sheep out on the moor is not the settlement's");

            Keep(s, crate, sheep);
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsTrue(Reason(c, animals), "animals to look after");
            Assert.IsFalse(Reason(c, prize));

            s.Player.Position = sheep.Position + new Vec3(1f, 0f, 0f);
            OpResult tie = s.DressAnimal(sheep.Id, Slot(bag, "animal_bowtie"));
            Assert.IsTrue(tie.Ok, tie.Message);
            Assert.AreEqual("animal_bowtie", sheep.BowTie);
            Assert.AreEqual(1, bag.Count("animal_bowtie"));
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsTrue(Reason(c, prize), string.Join(", ", c.MoraleReasons.Select(m => m.Reason)));
            Assert.AreEqual(1f, c.MoraleReasons.Where(m => m.Reason == prize).Sum(m => m.Points), 0.01f);

            s.Player.Position = sheep.Position + new Vec3(1f, 0f, 0f);
            Assert.IsTrue(s.UndressAnimal(sheep.Id).Ok);
            Assert.AreEqual("", sheep.BowTie);
            Assert.AreEqual(2, bag.Count("animal_bowtie"));
            Assert.IsFalse(s.UndressAnimal(sheep.Id).Ok, "nothing left to untie");
        }

        // ------------------------------------------------------------------ saves

        [Test]
        public void ASave_KeepsEverySheep_AndTheFeedAndWaterSetDown()
        {
            GameSession s = Farm(out Structure crate, out AnimalState sheep, out _);
            Keep(s, crate, sheep);
            Inventory bag = s.Player.Inventory;
            bag.TryAdd("animal_feed_bag", 1, -1, ItemState.Default.WithSpent(0.25f));
            Assert.IsTrue(s.PlaceFromItem(Slot(bag, "animal_feed_bag"), sheep.Position + new Vec3(-2f, 0f, 1f), 0f, new PlacementProbe(), out Structure feeder).Ok);
            bag.TryAdd("water_dish", 1, -1, ItemState.Default.WithFluid("water", 900));
            Assert.IsTrue(s.PlaceFromItem(Slot(bag, "water_dish"), sheep.Position + new Vec3(-1f, 0f, -2f), 0f, new PlacementProbe(), out Structure dish).Ok);
            sheep.BowTie = "animal_bowtie";
            sheep.Fleece = 0.4f;
            sheep.Fed = 0.6f;
            sheep.Watered = 0.7f;
            sheep.NeglectHours = 2.5;
            AnimalState led = LivestockRules.NewAnimal(s.World, new AnimalSeed { Key = "test:led", Position = s.Player.Position + new Vec3(0f, 0f, 2f) });
            bag.TryAdd("leash", 1);
            Assert.IsTrue(s.LeadAnimal(led.Id).Ok);

            var warnings = new List<string>();
            WorldState l = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "farm", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings, string.Join("\n", warnings));
            CollectionAssert.AreEquivalent(s.World.Animals.Keys, l.Animals.Keys);
            AnimalState b = l.Animals[sheep.Id];
            Assert.AreEqual(sheep.Name, b.Name);
            Assert.AreEqual(sheep.SeedKey, b.SeedKey);
            Assert.IsTrue(b.Kept);
            Assert.AreEqual("animal_bowtie", b.BowTie);
            Assert.AreEqual(0.4f, b.Fleece, 1e-5);
            Assert.AreEqual(0.6f, b.Fed, 1e-5);
            Assert.AreEqual(0.7f, b.Watered, 1e-5);
            Assert.AreEqual(2.5, b.NeglectHours, 1e-9);
            Assert.AreEqual(sheep.Home.X, b.Home.X, 1e-4);
            AnimalState lb = l.Animals[led.Id];
            Assert.IsTrue(lb.Led);
            Assert.AreEqual("leash", lb.Leash);
            Assert.AreEqual(9, LivestockRules.Left(TestSupport.Content, l.Structures[feeder.Id]), "three quarters of the feed left");
            Assert.AreEqual(900, LivestockRules.Left(TestSupport.Content, l.Structures[dish.Id]));
            Assert.AreEqual(s.World.Ids.NextValue, l.Ids.NextValue);
            Assert.IsEmpty(SaveValidator.Validate(l));
        }
    }
}
