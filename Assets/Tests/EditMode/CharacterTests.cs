using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Technology;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Who the survivor is: occupations and traits, the points they have to add up to, and what the manuals teach.</summary>
    public class CharacterTests
    {
        private static GameSession Quiet(int seed = 512)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            return s;
        }

        private static IReadOnlyDictionary<string, OccupationDefinition> Jobs => TestSupport.Content.Occupations;
        private static IReadOnlyDictionary<string, TraitDefinition> Traits => TestSupport.Content.Traits;

        private static SurvivorChoice Who(string job, params string[] traits) => new SurvivorChoice { Name = "Mara Bell", Occupation = job, Traits = traits.ToList() };

        private static GameSession Reload(GameSession s, out string text)
        {
            text = SaveSerializer.Serialize(s.World, "t", 0);
            var warnings = new List<string>();
            var again = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(text, TestSupport.Content, warnings));
            Assert.IsEmpty(warnings, string.Join("\n", warnings));
            again.Threats.SpawningEnabled = false;
            return again;
        }

        private static string Payload(GameSession s) => SaveSerializer.ParseObject(SaveSerializer.Serialize(s.World, "t", 0))["payload"]["World"].ToString();

        // ------------------------------------------------------------------ occupations and traits

        [Test]
        public void Points_MustAddUp_AndOppositesDoNotGoTogether()
        {
            Assert.AreEqual("", CharacterRules.Problem(Who("unemployed"), Jobs, Traits));
            Assert.AreEqual(2, CharacterRules.PointsLeft(Jobs["unemployed"], new[] { Traits["strong"] }));
            StringAssert.Contains("4 points over", CharacterRules.Problem(Who("unemployed", "strong", "athletic"), Jobs, Traits));
            Assert.AreEqual("", CharacterRules.Problem(Who("unemployed", "strong", "athletic", "slow_healer"), Jobs, Traits), "a weakness pays for it");
            StringAssert.Contains("do not go together", CharacterRules.Problem(Who("unemployed", "strong", "weak"), Jobs, Traits));
            StringAssert.Contains("twice", CharacterRules.Problem(Who("unemployed", "weak", "weak"), Jobs, Traits));
            StringAssert.Contains("occupation", CharacterRules.Problem(Who("astronaut"), Jobs, Traits));
            StringAssert.Contains("no trait", CharacterRules.Problem(Who("unemployed", "psychic"), Jobs, Traits));
            StringAssert.Contains("6 points over", CharacterRules.Problem(Who("burglar"), Jobs, Traits), "a trade that costs points needs weaknesses");
        }

        [Test]
        public void ContentErrors_AreFound()
        {
            var jobs = new Dictionary<string, OccupationDefinition>
            {
                ["pilot"] = new OccupationDefinition
                {
                    Id = "pilot", Name = "Pilot", Description = "Flew.", Skills = { ["flying"] = 2, [SkillIds.Building] = 14 },
                    Items = { new ItemAmount("jet", 1) }, Techs = { "electricity" }
                }
            };
            var traits = new Dictionary<string, TraitDefinition>
            {
                ["odd"] = new TraitDefinition { Id = "odd", Name = "Odd", Description = "Odd.", Cost = 2, Effects = { ["luck"] = 2f, [Mod.HungerRate] = 1.5f }, Excludes = { "even", "gone" } },
                ["even"] = new TraitDefinition { Id = "even", Name = "Even", Description = "Even.", Cost = 0 }
            };
            var errors = new List<string>();
            CharacterRules.Validate(jobs, traits, TestSupport.Content.Items.Contains, TestSupport.Content.Techs, errors);
            string all = string.Join("\n", errors);
            foreach (string expected in new[] { "unknown skill 'flying'", "level 14 is out of range", "unknown item 'jet'", "electricity needs metalworking", "'unemployed' is missing",
                "unknown effect 'luck'", "hunger.rate works against its cost", "not the other way round", "unknown trait 'gone'", "neither a strength nor a weakness", "does nothing" })
                StringAssert.Contains(expected, all);

            errors.Clear();
            CharacterRules.Validate(Jobs, Traits, TestSupport.Content.Items.Contains, TestSupport.Content.Techs, errors);
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void EveryOccupation_CanBePlayed_AndStartsWithWhatItSays()
        {
            foreach (OccupationDefinition job in Jobs.Values)
            {
                GameSession s = Quiet();
                // Weaknesses until the trade is paid for.
                SurvivorChoice who = Who(job.Id);
                foreach (TraitDefinition t in Traits.Values.Where(t => t.IsWeakness))
                    if (CharacterRules.PointsLeft(job, who.Traits.Select(x => Traits[x])) < 0) who.Traits.Add(t.Id);
                OpResult r = s.BeginAs(who);
                Assert.IsTrue(r.Ok, job.Id + ": " + r.Message);
                foreach (KeyValuePair<string, int> kv in job.Skills) Assert.AreEqual(kv.Value, s.SkillLevel(kv.Key), job.Id + " " + kv.Key);
                foreach (ItemAmount a in job.Items) Assert.AreEqual(a.Quantity, s.Player.Inventory.Count(a.ItemId), job.Id + " " + a.ItemId);
                foreach (string tech in job.Techs) Assert.IsTrue(s.World.Tech.IsUnlocked(tech), job.Id + " " + tech);
                Assert.IsFalse(s.BeginAs(who).Ok, "a life begins once");
            }
        }

        [Test]
        public void Traits_ChangeTheNumbers_OfWhatTheySay()
        {
            GameSession s = Quiet();
            Assert.IsTrue(s.BeginAs(Who("unemployed", "strong", "fast_reader")).Ok);
            Assert.AreEqual(55f * 1.11f, s.Player.Inventory.MaxWeight, 1e-3);
            Assert.AreEqual(35f * 1.17f, s.CarryComfort, 1e-3);
            Assert.AreEqual(1.1f, s.Modifier(Mod.MeleeDamage), 1e-4);
            Assert.AreEqual(1.5f, s.Modifier(Mod.ReadSpeed), 1e-4);
            // Skills and traits multiply.
            s.Player.Character.Skills.Set(SkillIds.Strength, SkillRules.PracticeFor(5));
            Assert.AreEqual(1.17f * 1.175f, s.Modifier(Mod.CarryComfort), 1e-3);

            GameSession slow = Quiet();
            Assert.IsTrue(slow.BeginAs(Who("nurse", "slow_learner")).Ok);
            Assert.AreEqual(0.75f * 1.25f, slow.LearningFactor(SkillIds.FirstAid), 1e-4, "one's own trade is learnt a quarter faster");
            Assert.AreEqual(0.75f, slow.LearningFactor(SkillIds.Building), 1e-4);

            GameSession eyes = Quiet();
            Assert.IsTrue(eyes.BeginAs(Who("unemployed", "keen_eyed")).Ok);
            Assert.AreEqual(0.05f, eyes.BonusFor(Mod.ExtraYield, SkillIds.Foraging), 1e-4);
            Assert.AreEqual(1.25f, eyes.Modifier(Mod.LootSpeed), 1e-4);
        }

        [Test]
        public void AHit_HurtsTheFrailMore()
        {
            float Hurt(params string[] traits)
            {
                GameSession s = Quiet(77);
                Assert.IsTrue(s.BeginAs(Who("unemployed", traits)).Ok);
                foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
                float hurt = 0f;
                s.Events.Subscribe<PlayerDamaged>(e => { if (hurt == 0f) hurt = e.Amount; });
                s.Zombies.Spawn(s.Player.Position + new Vec3(1f, 0f, 0f), "wanderer", new DeterministicRandom(3)).Mode = ZombieMode.Chase;
                for (int i = 0; i < 300 && hurt == 0f; i++) s.Update(0.1);
                return hurt;
            }
            float usual = Hurt();
            Assert.Greater(usual, 0f);
            Assert.AreEqual(usual * 1.2f, Hurt("frail"), 1e-3);
            Assert.AreEqual(usual * 0.85f, Hurt("thick_skinned"), 1e-3);
        }

        [Test]
        public void EveryTraitTells_WhatItDoes()
        {
            foreach (TraitDefinition t in Traits.Values)
            {
                List<string> lines = CharacterRules.Describe(t);
                Assert.AreEqual(t.Effects.Count + (Math.Abs(t.Learning - 1f) > 0.001f ? 1 : 0), lines.Count, t.Id);
                foreach (string line in lines) Assert.IsNotEmpty(line, t.Id);
            }
            CollectionAssert.AreEqual(new[] { "Learns everything 30% faster" }, CharacterRules.Describe(Traits["quick_learner"]));
            CollectionAssert.AreEqual(new[] { "Hunger\u00A0−20%" }, CharacterRules.Describe(Traits["small_appetite"]));
        }

        [Test]
        public void PresetsAndRandomSurvivors_CanAlwaysBePlayed()
        {
            Assert.AreEqual(3, CharacterRules.Presets.Count);
            foreach ((string label, SurvivorChoice choice) in CharacterRules.Presets) Assert.AreEqual("", CharacterRules.Problem(choice, Jobs, Traits), label);
            var jobs = new HashSet<string>();
            for (ulong seed = 1; seed <= 400; seed++)
            {
                SurvivorChoice c = CharacterRules.AnySurvivor(new DeterministicRandom(seed), Jobs, Traits);
                Assert.AreEqual("", CharacterRules.Problem(c, Jobs, Traits), "seed " + seed);
                jobs.Add(c.Occupation);
            }
            Assert.AreEqual(Jobs.Count, jobs.Count, "every trade turns up");
        }

        [Test]
        public void Names_AreKeptShortAndPlain()
        {
            Assert.AreEqual("Mara", CharacterRules.CleanName("  Mara \n"));
            Assert.AreEqual("bMara/b", CharacterRules.CleanName("<b>Mara</b>"), "no rich-text tags in the interface");
            Assert.AreEqual(CharacterRules.MaxNameLength, CharacterRules.CleanName(new string('x', 90)).Length);
            Assert.AreEqual("", CharacterRules.CleanName(null));
        }

        [Test]
        public void TheSurvivor_IsSaved_AndTheHeaderNamesThem()
        {
            GameSession s = Quiet();
            Assert.IsTrue(s.BeginAs(Who("burglar", "light_footed", "frail", "hearty_appetite", "always_thirsty")).Ok);
            s.World.Settings.XpRate = 2f;
            GameSession back = Reload(s, out string text);
            CharacterState who = back.Player.Character;
            Assert.AreEqual("Mara Bell", who.Name);
            Assert.AreEqual("burglar", who.Occupation);
            CollectionAssert.AreEqual(s.Player.Character.Traits, who.Traits);
            Assert.AreEqual(3, back.SkillLevel(SkillIds.Locks));
            Assert.AreEqual(2f, back.World.Settings.XpRate);
            foreach (string name in ModText.Names) Assert.AreEqual(ModText.IsBonus(name) ? s.Bonus(name) : s.Modifier(name), ModText.IsBonus(name) ? back.Bonus(name) : back.Modifier(name), 1e-6, name);
            Assert.AreEqual(Payload(s), Payload(back), "two saves of one state are the same");
            JObject env = SaveSerializer.ParseObject(text);
            StringAssert.Contains("Mara Bell", env["payload"]["Header"].ToString());
            StringAssert.Contains("burglar", env["payload"]["Header"].ToString());
        }

        [Test]
        public void TheChoice_DoesNotTouchTheWorld()
        {
            GameSession plain = Quiet(9001), chosen = Quiet(9001);
            ulong rng = chosen.Rng.State;
            Assert.IsTrue(chosen.BeginAs(Who("forester", "hearty_appetite")).Ok);
            Assert.AreEqual(rng, chosen.Rng.State);
            Assert.AreEqual(plain.World.Structures.Count, chosen.World.Structures.Count);
            Assert.AreEqual(plain.World.Drops.Count, chosen.World.Drops.Count, "everything fits in the backpack");
        }

        [Test]
        public void ATraitThatNoLongerExists_IsLeftOutNotFatal()
        {
            GameSession s = Quiet();
            s.Player.Character.Name = "Old Hand";
            s.Player.Character.Occupation = "chimney_sweep";
            s.Player.Character.Traits.Add("sooty");
            var warnings = new List<string>();
            var back = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "t", 0), TestSupport.Content, warnings));
            Assert.AreEqual(2, warnings.Count, "the player is told: " + string.Join("\n", warnings));
            Assert.AreEqual(0, back.Player.Character.Traits.Count);
            Assert.AreEqual(1f, back.Modifier(Mod.MeleeDamage));
            Assert.AreEqual("Old Hand", back.Player.Character.Name);
        }

        // ------------------------------------------------------------------ manuals

        [Test]
        public void EverySkillManual_BelongsToASkill()
        {
            List<ItemDefinition> manuals = TestSupport.Content.Items.All.Where(Manuals.IsManual).ToList();
            Assert.AreEqual(40, manuals.Count(d => string.IsNullOrEmpty(d.Readable.Teaches)), "the manuals that did nothing before");
            foreach (ItemDefinition d in manuals)
            {
                Assert.IsNotNull(SkillRules.Info(Manuals.SkillFor(d)), d.Id);
                Assert.AreEqual(60f, Manuals.Practice(d));
                Assert.AreEqual(d.Id.Contains("_set") ? 2f : 1.5f, Manuals.Learning(d), d.Id);
                StringAssert.Contains(SkillRules.Info(Manuals.SkillFor(d)).Name, Manuals.Describe(d));
            }
            Assert.AreEqual("", Manuals.Describe(TestSupport.Content.Items.Get("stone")));
        }

        private static void ReadToTheEnd(GameSession s, string id)
        {
            if (s.Player.Inventory.Count(id) == 0) s.Player.Inventory.TryAdd(id, 1);
            int slot = Enumerable.Range(0, s.Player.Inventory.SlotCount).First(i => s.Player.Inventory.GetSlot(i).ItemId == id);
            s.Player.Activity = default;
            OpResult r = s.Read(slot);
            Assert.IsTrue(r.Ok, r.Message);
            // Almost there, then the rest through the game's own tick.
            s.Player.Reading.Minutes = Math.Max(s.Player.Reading.Minutes, s.Content.Items.Get(id).Readable.Minutes - 1f);
            TestSupport.Run(s, s.World.Clock.SecondsPerGameHour / 20.0, 0.1);
            Assert.IsNull(s.Player.Reading, id);
        }

        [Test]
        public void AManual_TrainsItsSkillOnce_AndSpeedsUpTheRest()
        {
            GameSession s = Quiet();
            ReadToTheEnd(s, "book_carpentry");
            Assert.AreEqual(60f, s.Player.Character.Skills.Practice(SkillIds.Building), 1e-3);
            Assert.AreEqual(1.5f, s.LearningFactor(SkillIds.Building), 1e-4);
            Assert.AreEqual(1f, s.LearningFactor(SkillIds.Crafting), 1e-4);
            ReadToTheEnd(s, "book_carpentry");
            Assert.AreEqual(60f, s.Player.Character.Skills.Practice(SkillIds.Building), 1e-3, "the second time there is nothing new in it");
            ReadToTheEnd(s, "book_carpentry_set");
            Assert.AreEqual(60f + 60f * 1.5f, s.Player.Character.Skills.Practice(SkillIds.Building), 1e-3);
            Assert.AreEqual(2f, s.LearningFactor(SkillIds.Building), 1e-4, "the best one counts, not all of them");
            Assert.AreEqual(2f, Reload(s, out _).LearningFactor(SkillIds.Building), 1e-4);
        }

        [Test]
        public void ABookReadInAnOldSave_Counts()
        {
            GameSession s = Quiet();
            s.World.Tech.Progress[TechnologyState.Key(UnlockTrigger.ReadItem, "book_first_aid")] = 1;
            Assert.AreEqual(1.5f, Reload(s, out _).LearningFactor(SkillIds.FirstAid), 1e-4);
        }

        [Test]
        public void ABookPutDown_IsTakenUpWhereItWasLeft_AlsoAfterLoading()
        {
            GameSession s = Quiet();
            s.Player.Inventory.TryAdd("book_fishing", 1);
            Assert.IsTrue(s.Read(0).Ok);
            double hour = s.World.Clock.SecondsPerGameHour;
            TestSupport.Run(s, hour, 0.25);
            float read = s.Player.Reading.Minutes;
            Assert.AreEqual(60f, read, 1f);
            s.Player.Activity = new PlayerActivity { Moving = true };
            s.Update(0.1);
            Assert.IsNull(s.Player.Reading, "walking off puts it down");
            Assert.AreEqual(read, ReadingRules.HalfRead(s.Player, "book_fishing"), 0.5f);

            GameSession back = Reload(s, out _);
            back.Player.Activity = default;
            OpResult r = back.Read(0);
            Assert.IsTrue(r.Ok, r.Message);
            StringAssert.Contains("where you left off", r.Message);
            Assert.AreEqual(read, back.Player.Reading.Minutes, 0.5f);
            Assert.AreEqual(0f, ReadingRules.HalfRead(back.Player, "book_fishing"), "the open book is not also a bookmark");
        }

        [Test]
        public void OnlySoManyBookmarks_AreKept()
        {
            GameSession s = Quiet();
            string[] books = TestSupport.Content.Items.All.Where(Manuals.IsManual).Select(d => d.Id).Take(CharacterState.MaxHalfRead + 3).ToArray();
            foreach (string id in books)
            {
                s.Player.Inventory.ClearAll();
                s.Player.Inventory.TryAdd(id, 1);
                Assert.IsTrue(s.Read(0).Ok);
                s.Player.Reading.Minutes = 30f;
            }
            ReadingRules.Stop(s.Player);
            Assert.AreEqual(CharacterState.MaxHalfRead, s.Player.Character.HalfRead.Count);
            Assert.AreEqual(0f, ReadingRules.HalfRead(s.Player, books[0]), "the oldest is forgotten first");
            Assert.AreEqual(30f, ReadingRules.HalfRead(s.Player, books[books.Length - 1]));
        }
    }
}
