using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Falls and jumps, wounded limbs, wet clothes, water that is not safe, cooking heat, and needing a toilet.</summary>
    public sealed class BodyTests
    {
        [Test]
        public void FallsHurtByHeight()
        {
            Assert.AreEqual(0f, FallRules.Damage(1.1f), "a jump");
            Assert.AreEqual(0f, FallRules.Damage(FallRules.SafeMetres));
            float storey = FallRules.Damage(3.2f), two = FallRules.Damage(6.4f), three = FallRules.Damage(9.6f);
            Assert.That(storey, Is.InRange(4f, 15f));
            Assert.That(two, Is.InRange(45f, 85f));
            Assert.GreaterOrEqual(three, 100f);
            Assert.Greater(FallRules.Damage(3.2f, 1f), storey, "a full load makes it worse");
            Assert.AreEqual(0f, FallRules.BreakChance(3f));
            Assert.AreEqual(1f, FallRules.BreakChance(7f));
        }

        [Test]
        public void ABadFall_HurtsAndBreaksALeg_AndEndsJumping()
        {
            GameSession s = ConditionTests.Calm();
            float before = s.Player.Vitals.Health;
            s.Land(1.2f);
            Assert.AreEqual(before, s.Player.Vitals.Health);
            Assert.IsEmpty(s.Wounds);
            SurvivorFell fell = null;
            s.Events.Subscribe<SurvivorFell>(e => fell = e);
            Assert.IsTrue(s.Jump().Ok);
            s.Land(6.6f);
            Assert.IsNotNull(fell);
            Assert.IsTrue(fell.BrokeLeg);
            Assert.Less(s.Player.Vitals.Health, before - 40f);
            Assert.IsFalse(s.Player.Vitals.IsDead);
            Assert.IsTrue(s.Wounds.Any(w => w.Kind == WoundKind.Fracture && WoundRules.IsLeg(w)));
            Assert.AreEqual("You cannot jump on a broken leg.", s.Jump().Message);
            Assert.Less(s.SpeedMultiplier, 0.7f);
            s.Land(30f);
            Assert.IsTrue(s.Player.Vitals.IsDead);
            s.Land(30f);
        }

        [Test]
        public void ACreativeSurvivor_FallsUnhurt()
        {
            GameSession s = ConditionTests.Calm();
            s.World.Settings.Mode = GameMode.Creative;
            s.World.Settings.CreativeInvulnerable = true;
            s.Player.Vitals.Stamina = 50f;
            Assert.IsTrue(s.Jump().Ok);
            Assert.AreEqual(50f, s.Player.Vitals.Stamina);
            s.Land(40f);
            Assert.AreEqual(s.Player.Vitals.MaxHealth, s.Player.Vitals.Health);
        }

        [Test]
        public void AJump_TakesStamina()
        {
            GameSession s = ConditionTests.Calm();
            SurvivalState v = s.Player.Vitals;
            v.Stamina = 20f;
            Assert.IsTrue(s.Jump().Ok);
            Assert.AreEqual(20f - GameSession.JumpStamina, v.Stamina, 0.01f);
            v.Stamina = 3f;
            Assert.AreEqual("exhausted", s.Jump().Code);
        }

        [Test]
        public void WoundedLimbs_Matter()
        {
            var v = new SurvivalState();
            Assert.AreEqual(1f, WoundRules.SpeedFactor(v));
            Assert.AreEqual(1f, WoundRules.ArmFactor(v, 0.8f));
            Wound leg = WoundRules.Inflict(v, WoundKind.Deep, "left thigh");
            Assert.AreEqual(WoundRules.LegGashed, WoundRules.SpeedFactor(v));
            leg.Dressed = true;
            Assert.AreEqual(WoundRules.LegDressed, WoundRules.SpeedFactor(v));
            Assert.AreEqual(1f, WoundRules.ArmFactor(v, 0.8f));
            Wound arm = WoundRules.Inflict(v, WoundKind.Deep, "right forearm");
            Assert.AreEqual(0.8f, WoundRules.ArmFactor(v, 0.8f), 0.001f);
            Assert.AreEqual(1.4f, WoundRules.ArmFactor(v, 1.4f), 0.001f);
            arm.Dressed = true;
            Assert.AreEqual(0.9f, WoundRules.ArmFactor(v, 0.8f), 0.001f);
        }

        [Test]
        public void HeavyClothes_SlowTheSurvivor_WithinALimit()
        {
            GameSession s = ConditionTests.Calm();
            for (int i = 0; i < s.Worn.SlotCount; i++) s.Worn.SetSlotRaw(i, ItemStack.Empty);
            float free = s.SpeedMultiplier;
            ItemDefinition heavy = s.Content.Items.All.Where(d => d.Wear != null).OrderBy(d => d.Wear.Mobility).First();
            Assert.Less(heavy.Wear.Mobility, 1f);
            Assert.IsTrue(s.Player.Inventory.TryAdd(heavy.Id, 1));
            Assert.IsTrue(s.Wear(ConditionTests.SlotOf(s, heavy.Id)).Ok);
            Assert.Less(s.SpeedMultiplier, free);
            Assert.GreaterOrEqual(WearRules.Mobility(s.Worn, s.Content.Items), WearRules.MinMobility);
        }

        [Test]
        public void RainSoaksClothes_ThatWarmLess_AndDryAgain()
        {
            GameSession s = ConditionTests.Calm();
            ItemDefinition coat = s.Content.Items.All.Where(d => d.Wear != null && d.Wear.Insulation > 3f).OrderBy(d => d.Wear.Water).First();
            Assert.IsTrue(s.Player.Inventory.TryAdd(coat.Id, 1));
            Assert.IsTrue(s.Wear(ConditionTests.SlotOf(s, coat.Id)).Ok);
            float dry = WearRules.Insulation(s.Worn, s.Content.Items);
            s.Weather.ForceFront(WeatherKind.Storm, 3, true);
            ConditionTests.Hours(s, 2);
            float wet = WearRules.Wetness(s.Worn);
            Assert.Greater(wet, 0.5f);
            Assert.Less(WearRules.Insulation(s.Worn, s.Content.Items), dry * 0.75f);
            Assert.Greater(ConditionIcons.Level(ConditionIcon.Wet, s.Player, s.World.Settings, 0f), 0);
            s.Weather.ForceFront(WeatherKind.Clear, 50, true);
            ConditionTests.Hours(s, 5);
            Assert.AreEqual(0f, WearRules.Wetness(s.Worn), 0.01f);
        }

        [Test]
        public void OpenWater_IsNotSafe_ButOftenEnoughFine()
        {
            GameSession s = ConditionTests.Calm();
            Vec3 shore = Shore(s);
            s.Player.Position = shore;
            Assert.IsTrue(s.WaterInReach(shore, out string name, out bool sea));
            Assert.AreEqual("lake", name);
            Assert.IsFalse(sea);
            int sick = 0;
            const int drinks = 200;
            for (int i = 0; i < drinks; i++)
            {
                s.Player.Vitals.Thirst = 40f;
                s.Player.Vitals.Sickness = 0f;
                s.Player.NextActionTime = 0;
                OpResult r = s.DrinkFromWater();
                Assert.IsTrue(r.Ok, r.Message);
                bool upset = s.Player.Vitals.Sickness > 0f;
                if (upset) sick++;
                else Assert.AreEqual(60f, s.Player.Vitals.Thirst);
            }
            Assert.That(sick, Is.InRange(25, 80), "about one drink in four");
            s.Player.Vitals.Thirst = 100f;
            s.Player.NextActionTime = 0;
            Assert.AreEqual("not_thirsty", s.DrinkFromWater().Code);
        }

        /// <summary>A dry spot within reach of open water.</summary>
        private static Vec3 Shore(GameSession s)
        {
            WorldLayout l = s.World.Layout;
            for (float x = 4f; x < l.Size; x += 4f)
                for (float z = 4f; z < l.Size; z += 4f)
                    if (!l.IsWater(x, z) && l.IsWater(x + 2f, z)) return l.Ground(x, z);
            Assert.Fail("no shore");
            return default;
        }

        [Test]
        public void StovesAndCookers_CookWhenTheyHaveHeat()
        {
            GameSession s = ConditionTests.Calm();
            Vec3 at = s.Player.Position;
            Structure fire = TestSupport.Build(s.World, "campfire", at + new Vec3(1.5f, 0f, 0f));
            Assert.IsFalse(s.ItemUse.IsHot(fire), "an unlit fire");
            Assert.AreEqual("no_fire", s.ItemUse.Boil(0).Code);
            Structure cooker = TestSupport.Build(s.World, "placed_cooker", at + new Vec3(-1.5f, 0f, 0f));
            Assert.IsFalse(s.ItemUse.IsHot(cooker), "a cooker without power");
            Structure stove = TestSupport.Build(s.World, "stove", at + new Vec3(0f, 0f, 1.5f));
            Assert.IsTrue(s.ItemUse.IsHot(stove), "a gas stove");
            Assert.AreEqual(stove.Id, s.ItemUse.LitFireNear(at)?.Id);
        }

        [Test]
        public void HoldingItTooLong_EndsInAnAccident_AndABushHelps()
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            GameSession s = NewGameFactory.Create(TestSupport.Content, 20261107, settings);
            s.Threats.SpawningEnabled = false;
            s.World.Zombies.Clear();
            Assert.IsTrue(s.HasBodilyNeeds);
            SurvivalState v = s.Player.Vitals;
            v.Bladder = 80f;
            s.Player.Sheltered = true;
            Assert.AreEqual("indoors", s.RelieveOutdoors().Code);
            s.Player.Sheltered = false;
            Assert.IsTrue(s.RelieveOutdoors().Ok);
            Assert.AreEqual(0f, v.Bladder);
            v.Bladder = 99.9f;
            v.Hygiene = 80f;
            s.Weather.ForceFront(WeatherKind.Clear, 50, true);
            TestSupport.Run(s, 30, 0.25);
            Assert.Less(v.Bladder, 50f);
            Assert.Less(v.Hygiene, 40f);
        }
    }
}
