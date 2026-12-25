using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The survivor's fatigue and nerves: what raises and eases them, what they do, how far penalties may add up, the
    /// medicines and comforts, the icons that show it all, and saves from before any of it existed.
    /// </summary>
    public sealed class ConditionTests
    {
        internal static GameSession Calm(int seed = 12345, DifficultyPreset preset = DifficultyPreset.Survival)
        {
            GameSession s = TestSupport.NewSession(seed, preset);
            s.Threats.SpawningEnabled = false;
            s.World.Zombies.Clear();
            s.Weather.ForceFront(WeatherKind.Clear, 200, true);
            s.Player.Inventory.ClearAll();
            return s;
        }

        internal static void Hours(GameSession s, double hours)
        {
            for (double t = 0, end = hours * s.World.Clock.SecondsPerGameHour; t < end; t += 0.25)
            {
                s.Player.Vitals.Hunger = Math.Max(s.Player.Vitals.Hunger, 60f);
                s.Player.Vitals.Thirst = Math.Max(s.Player.Vitals.Thirst, 60f);
                s.Player.Vitals.Warmth = Math.Max(s.Player.Vitals.Warmth, 60f);
                s.Update(0.25);
            }
        }

        internal static ZombieState Infected(GameSession s, Vec3 offset) => s.Zombies.Spawn(s.Player.Position + offset, "wanderer", DeterministicRandom.Derive(5, "test"));

        internal static GameSession Reload(GameSession s) =>
            new GameSession(TestSupport.Content, SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "t", 1), TestSupport.Content, new List<string>()));

        private static IEnumerable<string> Mods() =>
            typeof(Mod).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue());

        [Test]
        public void ARestedCalmSurvivor_IsAffectedByNothing()
        {
            var v = new SurvivalState();
            var on = GameSettings.FromPreset(DifficultyPreset.Survival);
            foreach (string name in Mods())
            {
                Assert.AreEqual(1f, ConditionRules.Factor(name, null, v, on, false), name);
                Assert.AreEqual(1f, ConditionRules.Factor(name, new ConditionState(), v, on, false), name);
                Assert.AreEqual(0f, ConditionRules.Bonus(name, new ConditionState()), name);
            }
        }

        [Test]
        public void TheWorstDay_IsBad_ButNeverHopeless()
        {
            GameSession s = Calm();
            ConditionState c = s.Player.EnsureCondition();
            c.Fatigue = c.Panic = c.Stress = c.Boredom = 100f;
            c.InfectedHours = 65f;
            SurvivalState v = s.Player.Vitals;
            v.Hygiene = 0f;
            WoundRules.Inflict(v, WoundKind.Fracture, "left leg");
            WoundRules.Inflict(v, WoundKind.Deep, "right forearm");
            WoundRules.Inflict(v, WoundKind.Bite, "left hand");
            GameSettings set = s.World.Settings;
            float Factor(string name) => ConditionRules.Factor(name, c, v, set, false);
            Assert.GreaterOrEqual(Factor(Mod.StaminaRegen), 0.35f);
            Assert.LessOrEqual(Factor(Mod.SprintDrain), 1.4f);
            Assert.GreaterOrEqual(Factor(Mod.MeleeDamage), 0.55f);
            Assert.LessOrEqual(Factor(Mod.GunSpread), 2.4f);
            Assert.LessOrEqual(Factor(Mod.ReloadTime), 1.8f);
            foreach (string work in new[] { Mod.BuildSpeed, Mod.CraftSpeed, Mod.HarvestSpeed, Mod.LootSpeed, Mod.ReadSpeed }) Assert.GreaterOrEqual(Factor(work), 0.6f, work);
            Assert.GreaterOrEqual(s.SpeedMultiplier, GameSession.SlowestWalk, "whoever is alive can still limp away");
            foreach (string name in Mods()) Assert.IsFalse(float.IsNaN(Factor(name)) || float.IsInfinity(Factor(name)), name);
        }

        [Test]
        public void FatigueGrowsOverTheDay_AndWeighsOnTheSurvivor()
        {
            GameSession s = Calm();
            Hours(s, 10);
            ConditionState c = s.Player.Condition;
            Assert.AreEqual(ConditionRules.FatiguePerHour * 10f, c.Fatigue, 2f);
            Assert.AreEqual(1, ConditionIcons.Level(ConditionIcon.Tired, s.Player, s.World.Settings, 0f));
            c.Fatigue = 85f;
            Assert.Less(s.Modifier(Mod.StaminaRegen), 0.7f);
            Assert.Less(s.Modifier(Mod.MoveSpeed), 1f);
            c.WakefulHours = 4f;
            Assert.Greater(s.Modifier(Mod.StaminaRegen), 0.7f, "coffee hides some of it");
        }

        [Test]
        public void TheInfectedCloseBy_Frighten_AndItPasses()
        {
            GameSession s = Calm();
            ZombieState z = Infected(s, new Vec3(6f, 0f, 0f));
            z.Mode = ZombieMode.Idle;
            TestSupport.Run(s, 1.5, 0.1);
            float scared = s.Player.Condition.Panic;
            Assert.Greater(scared, 20f, "one in plain sight frightens at once");
            Assert.Greater(ConditionIcons.Level(ConditionIcon.Panic, s.Player, s.World.Settings, 0f), 0);
            s.World.Zombies.Clear();
            TestSupport.Run(s, 25, 0.25);
            Assert.AreEqual(0f, s.Player.Condition.Panic, 0.01f, "and it passes in seconds once they are gone");
            Assert.Greater(ConditionRules.ThreatPanic(4, 5f, false, 0), ConditionRules.ThreatPanic(1, 5f, false, 0));
            Assert.Greater(ConditionRules.ThreatPanic(1, 5f, true, 0), ConditionRules.ThreatPanic(1, 5f, false, 0), "worse in the dark");
            Assert.Less(ConditionRules.ThreatPanic(4, 5f, false, 100), ConditionRules.ThreatPanic(4, 5f, false, 0), "every kill hardens");
        }

        [Test]
        public void Nerves_DecideHowFarPanicGoes()
        {
            var on = GameSettings.FromPreset(DifficultyPreset.Survival);
            float Settles(float rate, float threat)
            {
                var c = new ConditionState();
                var i = new ConditionInputs { FatigueRate = 1f, PanicRate = rate, Threat = threat };
                for (int n = 0; n < 200; n++) ConditionRules.Tick(c, new SurvivalState(), on, i, 0.25f, 0.002f);
                return c.Panic;
            }
            Assert.AreEqual(40f, Settles(1f, 40f), 0.01f);
            Assert.AreEqual(24f, Settles(0.6f, 40f), 0.01f, "the brave stay calmer however long it lasts");
            Assert.AreEqual(60f, Settles(1.5f, 40f), 0.01f, "the nervous do not");
            Assert.AreEqual(100f, Settles(1.5f, 90f), 0.01f);
        }

        [Test]
        public void Boredom_TurnsIntoStress_AndABookOrARestHelps()
        {
            var i = new ConditionInputs { Sheltered = true, FatigueRate = 1f, PanicRate = 1f };
            var c = new ConditionState { Boredom = 70f };
            var v = new SurvivalState();
            Assert.Greater(ConditionRules.BoredomPerHour(c, i), 0f, "sitting indoors with nothing to do");
            Assert.Greater(ConditionRules.StressPerHour(c, v, i), 0f);
            i.Reading = true;
            Assert.Less(ConditionRules.BoredomPerHour(c, i), 0f);
            Assert.Less(ConditionRules.StressPerHour(c, v, i), 0f);
            i.Reading = false;
            i.Sheltered = false;
            i.Moving = true;
            Assert.Less(ConditionRules.BoredomPerHour(c, i), 0f, "so does getting out");
        }

        [Test]
        public void MedicinesWorkForHours_AndASecondDoseIsNotWasted()
        {
            GameSession s = Calm();
            WoundRules.Inflict(s.Player.Vitals, WoundKind.Fracture, "left leg").Splinted = false;
            ConditionState c = s.Player.EnsureCondition();
            float hurts = ConditionRules.Pain(s.Player.Vitals, c);
            Assert.IsTrue(s.Player.Inventory.TryAdd("painkillers", 2));
            int slot = SlotOf(s, "painkillers");
            OpResult r = s.UseItem(slot);
            Assert.IsTrue(r.Ok, r.Message);
            StringAssert.Contains("pain eases", r.Message);
            Assert.Less(ConditionRules.Pain(s.Player.Vitals, c), hurts * 0.5f);
            TestSupport.Run(s, 5, 0.25);
            r = s.UseItem(slot);
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("The last dose is still working.", r.Message);
            Assert.AreEqual(1, s.Player.Inventory.Count("painkillers"));
            Hours(s, 6);
            Assert.AreEqual(0f, c.PainkillerHours);
            Assert.IsTrue(s.UseItem(slot).Ok);
            foreach (string id in new[] { "painkillers", "sleeping_painkillers", "beta_blockers", "antidepressants" })
            {
                Assert.IsTrue(s.Content.Items.TryGet(id, out ItemDefinition d) && d.Consumable != null, id + " can be taken");
                Assert.IsNotNull(Remedies.Of(id));
            }
        }

        [Test]
        public void SmokingTakesAFlame_AndEasesStress()
        {
            GameSession s = Calm();
            string smoke = s.Content.Items.All.First(d => Remedies.IsSmoke(d.Id)).Id;
            Assert.IsTrue(s.Player.Inventory.TryAdd(smoke, 2));
            s.Player.EnsureCondition().Stress = 60f;
            OpResult r = s.UseItem(SlotOf(s, smoke));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("You need a lighter or matches.", r.Message);
            Assert.IsTrue(s.Player.Inventory.TryAdd("matches", 1, -1, NewItems.StateOf(s.Content.Items.Get("matches"))));
            for (int i = 0; i < 20 && s.Player.Inventory.Count(smoke) == 2; i++)
            {
                s.UseItem(SlotOf(s, smoke));
                TestSupport.Run(s, 2, 0.25);
            }
            Assert.AreEqual(1, s.Player.Inventory.Count(smoke));
            Assert.Less(s.Player.Condition.Stress, 50f);
        }

        [Test]
        public void SittingDownAndPlaying_EaseTheMind_OnlyNowAndThen()
        {
            GameSession s = Calm();
            ConditionState c = s.Player.EnsureCondition();
            c.Stress = c.Boredom = 80f;
            Assert.IsTrue(s.UseFitting("instrument", null, s.Player.Position, out _).Ok);
            TestSupport.Run(s, GameSession.RestDuration + 1);
            Assert.AreEqual(70f, c.Stress, 1f);
            Assert.AreEqual(50f, c.Boredom, 1f);

            int heard = s.Zombies.Noise.Events.Count;
            OpResult again = s.UseFitting("instrument", null, s.Player.Position, out _);
            Assert.IsFalse(again.Ok);
            StringAssert.Contains("enough", again.Message);
            Assert.AreEqual(heard, s.Zombies.Noise.Events.Count, "nothing was played");

            // Catching one's breath still works, for the body alone.
            s.Player.Vitals.Stamina = 10f;
            float stress = c.Stress;
            Assert.IsTrue(s.UseFitting("sofa", null, s.Player.Position, out _).Ok);
            TestSupport.Run(s, GameSession.RestDuration + 1);
            Assert.GreaterOrEqual(s.Player.Vitals.Stamina, 35f);
            Assert.AreEqual(stress, c.Stress, 1f);

            Hours(s, 1.1);
            Assert.IsTrue(s.UseFitting("instrument", null, s.Player.Position, out _).Ok);
        }

        [Test]
        public void SittingDown_TakesAMoment_AndMovingEndsIt()
        {
            GameSession s = Calm();
            SurvivalState v = s.Player.Vitals;
            v.Stamina = 10f;
            Assert.IsTrue(s.UseFitting("sofa", null, s.Player.Position, out _).Ok);
            Assert.IsTrue(s.Resting);
            Assert.AreEqual(10f, v.Stamina);
            s.Player.Activity = new PlayerActivity { Moving = true };
            s.Update(0.1);
            Assert.IsFalse(s.Resting);
            s.Player.Activity = default;
            ZombieState z = Infected(s, new Vec3(8f, 0f, 0f));
            z.Mode = ZombieMode.Chase;
            OpResult r = s.UseFitting("sofa", null, s.Player.Position, out _);
            Assert.IsFalse(r.Ok);
            StringAssert.Contains("infected", r.Message);
        }

        [Test]
        public void EveryIcon_HasNamesHintsAndADrawing_AndShowsWhatIsWrong()
        {
            GameSession s = Calm();
            var glyphs = new HashSet<string>();
            for (int i = 0; i < ConditionIcons.Count; i++)
            {
                var icon = (ConditionIcon)i;
                Assert.AreEqual(0, ConditionIcons.Level(icon, s.Player, s.World.Settings, 5f), icon + " at the start of a game");
                for (int level = 1; level <= 4; level++)
                {
                    Assert.IsNotEmpty(ConditionIcons.Name(icon, level));
                    Assert.IsNotEmpty(ConditionIcons.Hint(icon, level));
                }
                Assert.IsTrue(glyphs.Add(ConditionIcons.Glyph(icon)));
            }
            SurvivalState v = s.Player.Vitals;
            v.Hunger = 0f;
            v.Thirst = 15f;
            v.Warmth = 25f;
            v.Bladder = 95f;
            v.Hygiene = 10f;
            v.Sickness = 40f;
            WoundRules.Inflict(v, WoundKind.Deep, "chest");
            WoundRules.Inflict(v, WoundKind.Fracture, "left leg");
            int Level(ConditionIcon icon) => ConditionIcons.Level(icon, s.Player, s.World.Settings, PlayerState.CarryMaxKg);
            Assert.AreEqual(4, Level(ConditionIcon.Hungry));
            Assert.AreEqual(2, Level(ConditionIcon.Thirsty));
            Assert.AreEqual(2, Level(ConditionIcon.Cold));
            Assert.AreEqual(3, Level(ConditionIcon.Toilet));
            Assert.AreEqual(2, Level(ConditionIcon.Dirty));
            Assert.AreEqual(2, Level(ConditionIcon.Sick));
            Assert.AreEqual(3, Level(ConditionIcon.Bleeding));
            Assert.AreEqual(3, Level(ConditionIcon.Fracture));
            Assert.GreaterOrEqual(Level(ConditionIcon.Pain), 2);
            Assert.AreEqual(3, Level(ConditionIcon.Overloaded));
        }

        [Test]
        public void TheCondition_IsSaved_AndALoadedGameGoesOnTheSame()
        {
            GameSession s = Calm(77);
            ConditionState c = s.Player.EnsureCondition();
            c.Fatigue = 55f;
            c.Stress = 40f;
            c.Boredom = 20f;
            c.PainkillerHours = 2f;
            c.InfectedHours = 20f;
            c.InfectionHeldHours = 3f;
            c.InfectionTreated = true;
            c.Rolls = 9;
            Infected(s, new Vec3(14f, 0f, 3f));
            s.UseFitting("sofa", null, s.Player.Position, out _);
            TestSupport.Run(s, 3.3, 0.1);
            GameSession back = Reload(s);
            Assert.AreEqual(Payload(s), Payload(back), "two saves of one state are the same");
            Assert.AreEqual(c.Panic, back.Player.Condition.Panic);
            Assert.AreEqual(9, back.Player.Condition.Rolls);
            back.Threats.SpawningEnabled = false;
            TestSupport.Run(s, 40, 0.1);
            TestSupport.Run(back, 40, 0.1);
            foreach (PropertyInfo p in typeof(ConditionState).GetProperties()) Assert.AreEqual(p.GetValue(s.Player.Condition), p.GetValue(back.Player.Condition), p.Name);
        }

        /// <summary>The world as it is saved, without the envelope's time stamp.</summary>
        private static string Payload(GameSession s) => SaveSerializer.ParseObject(SaveSerializer.Serialize(s.World, "t", 1))["payload"]["World"].ToString();

        [Test]
        public void ASaveFromBefore_PlaysAsItDid()
        {
            GameSession s = Calm();
            JObject save = SaveSerializer.ParseObject(SaveSerializer.Serialize(s.World, "t", 1));
            string[] added = { "Condition", "Turned", "SleepNeeded", "Nerves", "Infection" };
            foreach (JProperty p in save.Descendants().OfType<JProperty>().Where(p => added.Contains(p.Name, StringComparer.OrdinalIgnoreCase)).ToList()) p.Remove();
            save["checksum"] = SaveSerializer.Checksum((JObject)save["payload"]);
            GameSession old = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(save.ToString(), TestSupport.Content, new List<string>()));
            old.Threats.SpawningEnabled = false;
            GameSettings set = old.World.Settings;
            Assert.IsFalse(set.SleepNeeded);
            Assert.IsFalse(set.Nerves);
            Assert.AreEqual(InfectionMode.Off, set.Infection);
            Infected(old, new Vec3(9f, 0f, 0f)).Mode = ZombieMode.Idle;
            TestSupport.Run(old, 60, 0.25);
            ConditionState c = old.Player.Condition;
            Assert.IsTrue(c == null || (c.Fatigue == 0f && c.Panic == 0f && c.Stress == 0f && c.Boredom == 0f && !c.Infected));
            for (int i = 0; i < 60; i++) old.WoundFromAttack(20f);
            Assert.IsFalse(old.Wounds.Any(w => w.Kind == WoundKind.Bite), "no bites in a game without the infection");
            Assert.AreEqual(InfectionStage.None, old.Infection);
        }

        [Test]
        public void NewGames_StartWithTheRulesOfTheirDifficulty()
        {
            foreach (DifficultyPreset preset in Enum.GetValues(typeof(DifficultyPreset)))
            {
                GameSettings set = GameSettings.FromPreset(preset);
                Assert.IsTrue(set.SleepNeeded, preset.ToString());
                Assert.IsTrue(set.Nerves, preset.ToString());
                Assert.AreEqual(preset == DifficultyPreset.Exploration ? InfectionMode.Off : InfectionMode.Bites, set.Infection, preset.ToString());
            }
        }

        internal static int SlotOf(GameSession s, string id)
        {
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == id) return i;
            return -1;
        }
    }
}
