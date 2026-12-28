using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Skills: levels from practice, what each level changes, where practice comes from, and saves.</summary>
    public class SkillTests
    {
        private static GameSession Quiet(int seed = 4410)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            return s;
        }

        private static void SetLevel(GameSession s, string skill, int level)
        {
            s.Player.Character.Skills.Set(skill, SkillRules.PracticeFor(level));
            s.RefreshCarryLimit();
        }

        private static float Practice(GameSession s, string skill) => s.Player.Character.Skills.Practice(skill);

        private static int SlotOf(GameSession s, string item)
        {
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == item) return i;
            return -1;
        }

        private static GameSession Reload(GameSession s)
        {
            string text = SaveSerializer.Serialize(s.World, "t", 0);
            var warnings = new List<string>();
            var again = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(text, TestSupport.Content, warnings));
            Assert.IsEmpty(warnings, string.Join("\n", warnings));
            again.Threats.SpawningEnabled = s.Threats.SpawningEnabled;
            return again;
        }

        [Test]
        public void Levels_ComeFromPractice_AndStopAtTen()
        {
            Assert.AreEqual(0, SkillRules.LevelAt(0f));
            Assert.AreEqual(0, SkillRules.LevelAt(49.9f));
            Assert.AreEqual(1, SkillRules.LevelAt(50f));
            Assert.AreEqual(3, SkillRules.LevelAt(250f));
            Assert.AreEqual(10, SkillRules.LevelAt(999999f));
            Assert.AreEqual(0.5f, SkillRules.Progress(25f), 1e-4);
            Assert.AreEqual(1f, SkillRules.Progress(5600f));

            var book = new SkillBook();
            Assert.IsTrue(book.IsEmpty);
            Assert.AreEqual(0, book.Gain(SkillIds.Building, 49f));
            Assert.AreEqual(1, book.Gain(SkillIds.Building, 2f));
            Assert.AreEqual(2, book.Gain(SkillIds.Building, 210f), "several levels at once count each");
            Assert.AreEqual(0, book.Gain("juggling", 100f), "an unknown skill is not learnt");
            Assert.AreEqual(0, book.Gain(SkillIds.Building, float.NaN));
            book.Gain(SkillIds.Building, 1e9f);
            Assert.AreEqual(5600f, book.Practice(SkillIds.Building), "practice stops at the top");
        }

        [Test]
        public void EveryEffect_NamesASkill_ReadsInWords_AndHelps()
        {
            foreach (SkillInfo skill in SkillRules.All)
                Assert.IsTrue(SkillRules.Effects.Any(e => e.Skill == skill.Id), $"{skill.Id} changes something");
            foreach (SkillEffect e in SkillRules.Effects)
            {
                Assert.IsNotNull(SkillRules.Info(e.Skill), e.Skill);
                Assert.IsTrue(ModText.Known(e.Target), e.Target);
                Assert.IsTrue(ModText.Helps(e.Target, e.At(1)), $"{e.Skill}/{e.Target} helps");
                Assert.Greater(e.At(10), 0f, $"{e.Skill}/{e.Target} stays above zero at the top");
                Assert.IsNotEmpty(ModText.Describe(e.Target, e.At(1)));
            }
            Assert.AreEqual("Building speed\u00A0+24%", ModText.Describe(Mod.BuildSpeed, 1.24f));
            Assert.AreEqual("Footstep noise\u00A0−25%", ModText.Describe(Mod.StepNoise, 0.75f));
            Assert.AreEqual("Chance to hotwire\u00A0+9%", ModText.Describe(Mod.HotwireChance, 0.09f));
            Assert.AreEqual("", ModText.Describe(Mod.BuildSpeed, 1f));
        }

        [Test]
        public void WithoutPractice_NothingChanges()
        {
            GameSession s = Quiet();
            foreach (string name in ModText.Names)
            {
                if (ModText.IsBonus(name)) Assert.AreEqual(0f, s.Bonus(name), name);
                else Assert.AreEqual(1f, s.Modifier(name), name);
            }
            Assert.AreEqual(PlayerState.CarryComfortKg, s.CarryComfort);
            Assert.AreEqual(PlayerState.CarryMaxKg, s.CarryMax);
            Assert.AreEqual(PlayerState.CarryMaxKg, s.Player.Inventory.MaxWeight);
        }

        [Test]
        public void Strength_CarriesMore_AlsoAfterLoading()
        {
            GameSession s = Quiet();
            var levels = new List<SkillImproved>();
            s.Events.Subscribe<SkillImproved>(levels.Add);
            s.Practise(SkillIds.Strength, 130f);
            Assert.AreEqual(2, s.SkillLevel(SkillIds.Strength));
            Assert.AreEqual(1, levels.Count, "one message for one jump");
            Assert.AreEqual(2, levels[0].Level);
            Assert.AreEqual(55f * 1.054f, s.Player.Inventory.MaxWeight, 1e-3);
            Assert.AreEqual(35f * 1.07f, s.CarryComfort, 1e-3);

            GameSession back = Reload(s);
            Assert.AreEqual(2, back.SkillLevel(SkillIds.Strength));
            Assert.AreEqual(55f * 1.054f, back.Player.Inventory.MaxWeight, 1e-3);
        }

        [Test]
        public void TheLoadThatSlowsYou_FollowsStrength()
        {
            GameSession s = Quiet();
            s.Player.Inventory.TryAdd("stone", 1);
            float each = TestSupport.Content.Items.Get("stone").Weight;
            s.Player.Inventory.MaxWeight = 0f;
            s.Player.Inventory.AddUpTo("stone", (int)(38f / each));
            Assert.Greater(s.CarriedWeight, PlayerState.CarryComfortKg);
            float weak = s.SpeedMultiplier;
            Assert.Less(weak, 1f);
            s.Player.Character.Skills.Set(SkillIds.Strength, SkillRules.PracticeFor(10));
            Assert.AreEqual(1f, s.SpeedMultiplier, 1e-4, "a strong back walks at full pace with the same load");
        }

        [Test]
        public void Building_FinishesFaster_CostsLessToMend_AndPaysPracticeOnlyWhenFinished()
        {
            GameSession s = Quiet();
            Vec3 at = s.Player.Position + new Vec3(1.5f, 0f, 0f);
            BuildingDefinition def = TestSupport.Content.Building("wall");
            Structure Blueprint()
            {
                Structure b = StructureFactory.Create(s.World, def, at, 0f, StructureState.Blueprint);
                b.PlayerBuilt = true;
                s.World.AddStructure(b);
                foreach (ItemAmount a in def.Cost) s.Player.Inventory.TryAdd(a.ItemId, a.Quantity);
                return b;
            }

            Structure wall = Blueprint();
            Assert.IsTrue(s.BuildStep(wall.Id, def.BuildSeconds * 0.5f).Ok);
            Assert.AreEqual(0.5f, s.Construction.WorkProgress01(wall), 0.01f);
            Assert.AreEqual(0f, Practice(s, SkillIds.Building), "half a wall teaches nothing, or blueprints could be milked");
            Assert.IsTrue(s.BuildStep(wall.Id, def.BuildSeconds).Ok);
            Assert.IsTrue(wall.IsComplete);
            Assert.AreEqual(SkillRules.BuildPractice(def.BuildSeconds), Practice(s, SkillIds.Building), 1e-3);

            // Mending: a skilled hand needs less.
            s.Player.Inventory.ClearAll();
            wall.Health = def.MaxHealth * 0.05f;
            int plain = s.RepairCostOf(wall).Sum(a => a.Quantity);
            SetLevel(s, SkillIds.Building, 10);
            List<ItemAmount> cheap = s.RepairCostOf(wall);
            Assert.LessOrEqual(cheap.Sum(a => a.Quantity), plain);
            Assert.IsFalse(s.Repair(wall.Id).Ok, "it still takes a hammer");
            s.Player.Inventory.TryAdd("hammer", 1);
            foreach (ItemAmount a in cheap) s.Player.Inventory.TryAdd(a.ItemId, a.Quantity);
            OpResult mended = s.Repair(wall.Id);
            Assert.IsTrue(mended.Ok, mended.Message);
            foreach (ItemAmount a in cheap) Assert.AreEqual(0, s.Player.Inventory.Count(a.ItemId), "exactly what the prompt asked for");

            s.Player.Inventory.ClearAll();
            Structure second = Blueprint();
            Assert.IsTrue(s.BuildStep(second.Id, def.BuildSeconds * 0.5f).Ok);
            Assert.AreEqual(0.9f, s.Construction.WorkProgress01(second), 0.01f, "half the time does 90 % at level 10");
        }

        [Test]
        public void Demolishing_GivesMoreBack_ToASkilledBuilder()
        {
            BuildingDefinition def = TestSupport.Content.Buildings.Values.First(b => b.Cost.Any(a => a.Quantity >= 10) && !b.FromItem);
            int Refund(int level)
            {
                GameSession s = Quiet();
                s.Player.Inventory.MaxWeight = 0f;
                SetLevel(s, SkillIds.Building, level);
                Structure b = TestSupport.Build(s.World, def.Id, s.Player.Position + new Vec3(1.5f, 0f, 0f));
                b.PlayerBuilt = true;
                Assert.IsTrue(s.Demolish(b.Id).Ok);
                int n = def.Cost.Sum(a => s.Player.Inventory.Count(a.ItemId));
                foreach (WorldDrop d in s.World.Drops.Values) n += def.Cost.Sum(a => d.Contents.Count(a.ItemId));
                return n;
            }
            Assert.AreEqual(def.Cost.Sum(a => a.Quantity / 2), Refund(0));
            Assert.AreEqual(def.Cost.Sum(a => (int)Math.Floor(a.Quantity * 0.7f)), Refund(10));
        }

        [Test]
        public void Crafting_TakesLess_TheMoreYouHaveMade_AndCookingHasItsOwnSkill()
        {
            GameSession s = Quiet();
            RecipeDefinition rope = s.Content.Recipe("rope");
            foreach (ItemAmount a in rope.Inputs) s.Player.Inventory.TryAdd(a.ItemId, a.Quantity * 2);
            Assert.IsTrue(s.Craft("rope").Ok);
            Assert.AreEqual(rope.Duration, s.Player.Crafting.Jobs[0].Duration);
            SetLevel(s, SkillIds.Crafting, 5);
            Assert.IsTrue(s.Craft("rope").Ok);
            Assert.AreEqual(rope.Duration / 1.3f, s.Player.Crafting.Jobs[1].Duration, 1e-4);
            Assert.AreEqual(1f, s.ModifierFor(Mod.CraftSpeed, SkillIds.Cooking), "making rope does not make a cook");
            float before = Practice(s, SkillIds.Crafting);
            TestSupport.Run(s, rope.Duration * 2 + 1, 0.25);
            Assert.AreEqual(0, s.Player.Crafting.Jobs.Count);
            Assert.AreEqual(before + 2 * SkillRules.RecipePractice(rope.Category, rope.Duration), Practice(s, SkillIds.Crafting), 1e-3);

            Assert.AreEqual(SkillIds.Cooking, SkillRules.ForRecipe("Baking"));
            Assert.AreEqual(0f, SkillRules.RecipePractice("Unpacking", 1f), "opening packets over and over teaches nothing");
            Assert.AreEqual(15f, SkillRules.RecipePractice("Smelting", 300f));
        }

        [Test]
        public void ACookedMeal_FillsMore_FromAPractisedCook()
        {
            float Fill(int level)
            {
                GameSession s = Quiet();
                SetLevel(s, SkillIds.Cooking, level);
                ItemDefinition meat = s.Content.Items.All.First(d => d.Food != null && d.Food.Cookable && !d.Food.Sealed && d.Food.Hunger >= 10f && d.Food.Hunger < 40f);
                s.Player.Inventory.TryAdd(meat.Id, 1);
                Structure fire = TestSupport.Build(s.World, "campfire", s.Player.Position + new Vec3(1.5f, 0f, 0f));
                fire.Heater.Fuel.TryAdd("wood", 5);
                fire.Heater.Lit = true;
                OpResult cooked = s.ItemUse.Cook(SlotOf(s, meat.Id));
                Assert.IsTrue(cooked.Ok, cooked.Message);
                Assert.Greater(Practice(s, SkillIds.Cooking), SkillRules.PracticeFor(level) - 1e-3f);
                s.World.Clock.Advance(20.0);
                s.Player.Vitals.Hunger = 10f;
                OpResult eaten = s.ItemUse.Eat(SlotOf(s, meat.Id));
                Assert.IsTrue(eaten.Ok, eaten.Message);
                return s.Player.Vitals.Hunger - 10f;
            }
            float plain = Fill(0);
            Assert.AreEqual(plain * 1.2f, Fill(10), 0.05f);
        }

        [Test]
        public void TreatingAWound_IsPractice_AndHealsMore()
        {
            float Heal(int level)
            {
                GameSession s = Quiet();
                SetLevel(s, SkillIds.FirstAid, level);
                s.Player.Vitals.Health = 40f;
                WoundRules.Inflict(s.Player.Vitals, WoundKind.Cut, "left forearm");
                s.Player.Inventory.TryAdd("bandage", 1);
                float practice = Practice(s, SkillIds.FirstAid);
                OpResult r = s.TreatWound(0, SlotOf(s, "bandage"));
                Assert.IsTrue(r.Ok, r.Message);
                if (level < 10) Assert.AreEqual(practice + 8f, Practice(s, SkillIds.FirstAid), 1e-3);
                return s.Player.Vitals.Health - 40f;
            }
            float plain = Heal(0);
            Assert.Greater(plain, 0f, "a bandage still gives the health it always gave");
            Assert.AreEqual(plain * 1.5f, Heal(10), 1e-3);
        }

        [Test]
        public void Gathering_IsQuicker_AndSometimesGivesOneMore_FromItsOwnStream()
        {
            GameSession s = Quiet();
            ResourceNodeState node = s.World.ResourceNodes.Values.First(n => TestSupport.Content.Node(n.DefId).RequiredTool == ToolType.None && !n.Depleted && TestSupport.Content.Node(n.DefId).Yields.Any(y => y.Chance >= 1f));
            s.Player.Position = node.Position;
            ulong rng = s.Rng.State;
            var got = new List<ItemAmount>();
            Assert.IsTrue(s.Harvest(node.Id, got).Ok);
            Assert.AreEqual(1.5f, Practice(s, SkillIds.Foraging), 1e-4);
            double plain = s.Player.NextActionTime - s.Now;
            ulong after = s.Rng.State;

            // The same harvest again by a master: the world's own stream moves exactly as before.
            int extra = 0;
            for (int i = 0; i < 60; i++)
            {
                SetLevel(s, SkillIds.Foraging, 10);
                node.Depleted = false;
                node.RemainingHarvests = 5;
                s.Rng.State = rng;
                s.Player.Vitals.Stamina = 100f;
                s.Player.Inventory.ClearAll();
                s.World.Clock.Advance(30.0);
                var more = new List<ItemAmount>();
                Assert.IsTrue(s.Harvest(node.Id, more).Ok);
                Assert.AreEqual(after, s.Rng.State, "the extra roll never moves the world's stream");
                Assert.AreEqual(plain / 1.4, s.Player.NextActionTime - s.Now, 1e-4);
                extra += more.Sum(a => a.Quantity) - got.Sum(a => a.Quantity);
                Assert.AreEqual(more.Sum(a => a.Quantity), TestSupport.TotalUnits(s.Player.Inventory), "what is reported is what is in the backpack");
            }
            Assert.That(extra, Is.InRange(15, 45), "about half the time at level 10");
        }

        [Test]
        public void Farming_TeachesByHand_AndSavesACrop()
        {
            GameSession s = Quiet();
            s.World.Tech.Unlocked.Add("agriculture");
            Structure bed = TestSupport.Build(s.World, "planter_bed", s.Player.Position + new Vec3(2f, 0f, 0f));
            s.Player.Inventory.TryAdd("carrot_seed", 1);
            s.Player.Inventory.TryAdd("water_bottle", 1);
            Assert.IsFalse(s.HarvestCrop(bed.Id).Ok);
            Assert.AreEqual(0f, Practice(s, SkillIds.Farming), "a refusal teaches nothing");
            Assert.IsTrue(s.PlantCrop(bed.Id, "carrot_seed").Ok);
            Assert.IsTrue(s.WaterCrop(bed.Id).Ok);
            Assert.AreEqual(3f, Practice(s, SkillIds.Farming), 1e-4);
            bed.Crop.Growth = 1f;
            Assert.IsTrue(s.HarvestCrop(bed.Id).Ok);
            Assert.AreEqual(9f, Practice(s, SkillIds.Farming), 1e-4);

            int saved = 0;
            SetLevel(s, SkillIds.Farming, 10);
            for (int i = 0; i < 40; i++)
            {
                s.World.Clock.Advance(7.0);
                s.Player.Inventory.ClearAll();
                bed.Crop.SeedId = "carrot_seed";
                bed.Crop.Growth = 1f;
                OpResult r = s.HarvestCrop(bed.Id);
                Assert.IsTrue(r.Ok, r.Message);
                if (r.Message.Contains("one more")) saved++;
            }
            Assert.That(saved, Is.InRange(10, 30));
        }

        [Test]
        public void HotwiringLatchesAndVehicleRepairs_FollowTheSkill()
        {
            GameSession s = Quiet();
            VehicleState pickup = s.World.Vehicles.Values.First(v => v.SeedKey == "vehicle:hartley_pickup");
            pickup.Locked = false;
            s.Player.Position = pickup.Position + new Vec3(2.2f, 0f, 0f);
            Assert.IsTrue(s.Vehicles.Enter(pickup.Id).Ok);
            Assert.IsTrue(s.Vehicles.CanTryHotwire(out _, out float plain));
            SetLevel(s, SkillIds.Mechanics, 5);
            Assert.IsTrue(s.Vehicles.CanTryHotwire(out _, out float skilled));
            Assert.AreEqual(Math.Min(0.95f, plain + 0.15f), skilled, 1e-3, "the prompt shows the chance that will be rolled");
            s.Vehicles.Exit();

            pickup.Tyres = 5f;
            s.Player.Position = pickup.Position + new Vec3(2.2f, 0f, 0f);
            s.Player.Inventory.TryAdd("hammer", 1);
            s.Player.Inventory.TryAdd("mechanical_parts", 1);
            s.Player.Inventory.TryAdd("scrap_metal", 2);
            float before = Practice(s, SkillIds.Mechanics);
            OpResult r = s.Vehicles.Repair(pickup.Id, VehicleComponent.Tyres);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(5f + 50f * 1.3f, pickup.Tyres, 1e-3);
            Assert.AreEqual(before + 15f, Practice(s, SkillIds.Mechanics), 1e-3);
            Assert.AreEqual(0f, s.Bonus(Mod.LockChance));
            SetLevel(s, SkillIds.Locks, 5);
            Assert.AreEqual(0.2f, s.Bonus(Mod.LockChance), 1e-4);
        }

        [Test]
        public void MovingTrainsTheBody_OnFootOnly()
        {
            GameSession s = Quiet();
            Vec3 at = s.Player.Position;
            s.ReportPlayerTransform(at, 0f, new PlayerActivity { Moving = true, Sprinting = true });
            TestSupport.Run(s, 10.0, 0.1);
            Assert.AreEqual(1f, Practice(s, SkillIds.Fitness), 0.05f);
            float fitness = Practice(s, SkillIds.Fitness);
            s.ReportPlayerTransform(at, 0f, new PlayerActivity { Moving = true, Sprinting = true, Flying = true });
            TestSupport.Run(s, 5.0, 0.1);
            Assert.AreEqual(fitness, Practice(s, SkillIds.Fitness), "flying is no exercise");

            // Creeping past infected that have not noticed.
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            s.ReportPlayerTransform(at, 0f, new PlayerActivity { Moving = true, Crouching = true });
            TestSupport.Run(s, 5.0, 0.1);
            Assert.AreEqual(0f, Practice(s, SkillIds.Stealth), "there is nobody to creep past");
            ZombieState z = s.Zombies.Spawn(at + new Vec3(18f, 0f, 0f), "wanderer", new DeterministicRandom(5));
            z.Mode = ZombieMode.Chase;
            Assert.AreEqual(0f, Practice(s, SkillIds.Stealth));
            z.Mode = ZombieMode.Idle;
            for (int i = 0; i < 100; i++)
            {
                z.Mode = ZombieMode.Idle;
                z.Position = at + new Vec3(18f, 0f, 0f);
                s.Player.Activity = new PlayerActivity { Moving = true, Crouching = true, Flying = false };
                s.Update(0.1);
            }
            Assert.That(Practice(s, SkillIds.Stealth), Is.InRange(1.0f, 1.8f));
        }

        [Test]
        public void ASoftStep_IsHeardLessFar()
        {
            float Heard(int level)
            {
                GameSession s = Quiet();
                SetLevel(s, SkillIds.Stealth, level);
                s.Update(0.5);
                s.ReportPlayerTransform(s.Player.Position, 0f, new PlayerActivity { Moving = true, Sprinting = true });
                return s.Modifier(Mod.StepNoise);
            }
            Assert.AreEqual(1f, Heard(0));
            Assert.AreEqual(0.5f, Heard(10), 1e-4);
        }

        [Test]
        public void AWeaponUsesItsOwnSkill()
        {
            GameSession s = Quiet();
            SetLevel(s, SkillIds.Blades, 10);
            Assert.AreEqual(1f, s.Modifier(Mod.MeleeDamage), "bare hands are not blades");
            s.Player.Inventory.TryAdd("hunting_knife", 1);
            s.Player.SelectedHotbar = SlotOf(s, "hunting_knife");
            Assert.AreEqual(SkillIds.Blades, GameSession.MeleeSkill(s.EquippedItem));
            Assert.AreEqual(1.5f, s.Modifier(Mod.MeleeDamage), 1e-4);
            Assert.AreEqual(0.7f, s.Modifier(Mod.MeleeStamina), 1e-4);
            Assert.AreEqual(SkillIds.Blunt, GameSession.MeleeSkill(TestSupport.Content.Items.Get("baseball_bat")));
            Assert.AreEqual(SkillIds.Blunt, GameSession.MeleeSkill(TestSupport.Content.Items.Get("hammer")));
            Assert.AreEqual(SkillIds.Blunt, GameSession.MeleeSkill(null));
        }

        [Test]
        public void TheWorldsLearningRate_Counts()
        {
            GameSession s = Quiet();
            s.World.Settings.XpRate = 3f;
            s.Practise(SkillIds.Locks, 10f);
            Assert.AreEqual(30f, Practice(s, SkillIds.Locks), 1e-4);
        }

        [Test]
        public void AnOldSave_HasNoCharacter_AndWritesNone()
        {
            GameSession s = Quiet();
            JObject env = SaveSerializer.ParseObject(SaveSerializer.Serialize(s.World, "t", 0));
            Assert.IsNull(env["payload"]["World"]["Player"]["Character"], "nothing learnt, nothing written");
            GameSession back = Reload(s);
            Assert.IsTrue(back.Player.Character.IsBlank);
            Assert.AreEqual(1f, back.Modifier(Mod.CraftSpeed));
        }

        [Test]
        public void ALoadedGame_LearnsExactlyLikeTheUnsavedOne()
        {
            GameSession a = Quiet(991);
            a.Practise(SkillIds.Cooking, 73.1f);
            a.Practise(SkillIds.Building, 12.7f);
            a.Player.Inventory.TryAdd("rope", 1);
            GameSession b = Reload(a);
            foreach (GameSession s in new[] { a, b })
            {
                s.ReportPlayerTransform(s.Player.Position, 0f, new PlayerActivity { Moving = true, Sprinting = true });
                TestSupport.Run(s, 7.3, 0.05);
                s.ReportPlayerTransform(s.Player.Position, 0f, new PlayerActivity { Moving = true, Crouching = true });
                TestSupport.Run(s, 7.3, 0.05);
            }
            string A = SaveSerializer.ParseObject(SaveSerializer.Serialize(a.World, "x", 0))["payload"]["World"]["Player"].ToString();
            string B = SaveSerializer.ParseObject(SaveSerializer.Serialize(b.World, "x", 0))["payload"]["World"]["Player"].ToString();
            Assert.AreEqual(A, B);
        }
    }
}
