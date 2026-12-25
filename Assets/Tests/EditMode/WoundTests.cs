using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Wounds and first aid: wounds from the infected, glass and crashes; bleeding, infection, fever and healing over game
    /// hours; dressings, disinfectant, antibiotics, stitches and splints, and the instruments that take glass out, lance an
    /// infection, examine and cut a dressing off; every refusal saying why; and the wounds kept in the save.
    /// </summary>
    public sealed class WoundTests
    {
        private static GameSession Patient()
        {
            GameSession s = TestSupport.NewSession();
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            s.Player.Vitals.Hunger = 100f;
            s.Player.Vitals.Thirst = 100f;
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

        private static OpResult Treat(GameSession s, Wound w, string id) => s.TreatWound(Index(s, w), Slot(s, id));

        private static int Index(GameSession s, Wound w)
        {
            for (int i = 0; i < s.Wounds.Count; i++)
                if (ReferenceEquals(s.Wounds[i], w)) return i;
            return -1;
        }

        /// <summary>Runs the session for <paramref name="hours"/> game hours in 0.25 s steps (the session takes no longer step).</summary>
        private static void Hours(GameSession s, double hours) => TestSupport.Run(s, hours * s.World.Clock.SecondsPerGameHour, 0.25);

        [Test]
        public void TheInfected_LeaveWounds_ThatBleed_UntilDressed()
        {
            GameSession s = Patient();
            // Hard blows leave wounds, rolled from the saved session stream: the same stream gives the same wounds.
            var kinds = new List<string>();
            for (int i = 0; i < 40; i++) s.WoundFromAttack(20f);
            foreach (Wound w in s.Wounds) kinds.Add(w.Kind + "@" + w.Place);
            Assert.Greater(s.Wounds.Count, 8, "hard blows usually leave wounds");
            Assert.IsTrue(s.Player.Vitals.Wounds.Exists(w => w.Kind == WoundKind.Deep), "some go deep");
            Assert.IsTrue(s.Player.Vitals.Wounds.Exists(w => w.Kind == WoundKind.Cut) && s.Player.Vitals.Wounds.Exists(w => w.Kind == WoundKind.Scratch));
            GameSession again = Patient();
            for (int i = 0; i < 40; i++) again.WoundFromAttack(20f);
            var kinds2 = new List<string>();
            foreach (Wound w in again.Wounds) kinds2.Add(w.Kind + "@" + w.Place);
            CollectionAssert.AreEqual(kinds, kinds2, "deterministic");

            s = Patient();
            Wound cut = WoundRules.Inflict(s.Player.Vitals, WoundKind.Cut, "left forearm");
            Assert.IsTrue(WoundRules.IsBleeding(s.Player.Vitals));
            StringAssert.Contains("bleeding", WoundRules.Status(s.Player.Vitals));
            Assert.IsTrue(WoundRules.NeedsCare(s.Player.Vitals));
            float before = s.Player.Vitals.Health;
            Hours(s, 1);
            Assert.AreEqual(before - WoundRules.CutBleedPerHour, s.Player.Vitals.Health, 0.6f, "a cut bleeds 4 health a game hour");
            Give(s, "bandage");
            OpResult r = Treat(s, cut, "bandage");
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsFalse(cut.Bleeding);
            Assert.IsTrue(cut.Dressed);
            Assert.AreEqual(0, s.Player.Inventory.Count("bandage"), "the bandage is used");
            Assert.IsFalse(WoundRules.NeedsCare(s.Player.Vitals), "a dressed cut only heals");
            Assert.AreEqual("a wound healing", WoundRules.Status(s.Player.Vitals));
            StringAssert.Contains("dressed already", s.TreatProblem(Index(s, cut), Give(s, "bandage")));
        }

        [Test]
        public void ADeepGash_ClotsUnderADressing_OrIsStitched_WithANeedleAndAHolder()
        {
            GameSession s = Patient();
            Wound deep = WoundRules.Inflict(s.Player.Vitals, WoundKind.Deep, "right forearm");
            Give(s, "bandaid");
            StringAssert.Contains("too small", s.TreatProblem(Index(s, deep), Slot(s, "bandaid")));
            Give(s, "bandage");
            Assert.IsTrue(Treat(s, deep, "bandage").Ok);
            Assert.IsTrue(deep.Bleeding, "a dressing only slows a deep gash");
            Assert.AreEqual(WoundRules.DeepBleedPerHour * 0.25f, WoundRules.BleedPerHour(deep), 1e-3);
            Hours(s, WoundRules.ClotHours + 0.2);
            Assert.IsFalse(deep.Bleeding, "it clots under the dressing in the end");

            s = Patient();
            deep = WoundRules.Inflict(s.Player.Vitals, WoundKind.Deep, "right forearm");
            Give(s, "suture_needle");
            StringAssert.Contains("needle holder or forceps", s.TreatProblem(Index(s, deep), Slot(s, "suture_needle")));
            Give(s, "suture_needle_holder");
            int holder = Slot(s, "suture_needle_holder");
            int wear = s.Player.Inventory.GetSlot(holder).Durability;
            OpResult r = Treat(s, deep, "suture_needle");
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsTrue(deep.Stitched && !deep.Bleeding);
            Assert.AreEqual(0, s.Player.Inventory.Count("suture_needle"), "the needle is used");
            Assert.Less(s.Player.Inventory.GetSlot(holder).Durability, wear, "the holder wears");
            StringAssert.Contains("stitched already", s.TreatProblem(Index(s, deep), holder));

            // With the holder selected, a needle from the backpack is used.
            Wound cut = WoundRules.Inflict(s.Player.Vitals, WoundKind.Cut, "left hand");
            StringAssert.Contains("suture needle", s.TreatProblem(Index(s, cut), holder));
            Give(s, "suture_needle");
            Assert.IsTrue(s.TreatWound(Index(s, cut), holder).Ok);
            Assert.IsTrue(cut.Stitched);

            // Stitched and clean, it heals and is gone.
            Give(s, "disinfectant");
            Assert.IsTrue(Treat(s, deep, "disinfectant").Ok);
            Give(s, "alcohol_bandage");
            Assert.IsTrue(Treat(s, deep, "alcohol_bandage").Ok);
            Hours(s, 11);
            Assert.Less(deep.Severity, WoundRules.StartSeverity(WoundKind.Deep) - 25f);
            Assert.AreEqual(0f, deep.Infection, 1e-3, "kept clean, it does not go bad");
        }

        [Test]
        public void Glass_MustComeOut_BeforeTheWoundIsDressed()
        {
            GameSession s = Patient();
            Wound glass = s.Injure(WoundKind.Shard, "right hand", "Glass leaves");
            Assert.IsTrue(glass.Embedded && glass.Bleeding);
            StringAssert.Contains("glass", WoundRules.Status(s.Player.Vitals));
            Give(s, "bandage");
            StringAssert.Contains("Take the glass out first", s.TreatProblem(Index(s, glass), Slot(s, "bandage")));
            Assert.AreEqual(-1, s.WoundFor(Slot(s, "bandage")), "nothing a bandage can do yet");
            Give(s, "tweezers");
            Assert.AreEqual(Index(s, glass), s.WoundFor(Slot(s, "tweezers")));
            Assert.IsTrue(Treat(s, glass, "tweezers").Ok);
            Assert.IsFalse(glass.Embedded);
            StringAssert.Contains("no glass", s.TreatProblem(Index(s, glass), Slot(s, "tweezers")));
            Assert.IsTrue(s.UseItem(Slot(s, "bandage")).Ok, "using a bandage dresses the most pressing wound");
            Assert.IsFalse(glass.Bleeding);

            // Smashing a car window bare-handed can leave glass; with gloves on it never does.
            Assert.IsTrue(WoundRules.IsHand(glass));
        }

        [Test]
        public void AnUncleanWound_GoesBad_GivesFever_AndIsTreated()
        {
            GameSession s = Patient();
            Wound cut = WoundRules.Inflict(s.Player.Vitals, WoundKind.Cut, "left calf");
            cut.Bleeding = false;
            // Past what the body copes with, before it shows: that window is 10 to 15 now that an infection shows sooner.
            Hours(s, 2.3);
            Assert.That(cut.Infection, Is.InRange(WoundRules.Established, WoundRules.InfectionShows), "left open and dirty, it goes bad");
            Assert.IsFalse(WoundRules.InfectionKnown(cut), "not showing yet");
            Assert.AreEqual("a wound not healing", WoundRules.Status(s.Player.Vitals), "but anyone sees that it does not close");
            Give(s, "scalpel");
            StringAssert.Contains("examine it first", s.TreatProblem(Index(s, cut), Slot(s, "scalpel")));
            Give(s, "stethoscope");
            OpResult look = Treat(s, cut, "stethoscope");
            Assert.IsTrue(look.Ok);
            StringAssert.Contains("infection", look.Message);
            Assert.IsTrue(WoundRules.InfectionKnown(cut), "examined, the infection is known");
            StringAssert.Contains("infection", WoundRules.Describe(cut));
            float severity = cut.Severity;
            Hours(s, 4);
            Assert.Greater(cut.Infection, WoundRules.Established, "past 10 it grows by itself");
            Assert.AreEqual(severity, cut.Severity, 1e-3, "an infected wound does not heal");
            Assert.Greater(s.Player.Vitals.Sickness, 0f, "fever");
            Give(s, "antibiotics");
            Assert.IsTrue(Treat(s, cut, "antibiotics").Ok);
            Assert.AreEqual(0f, cut.Infection, 1e-3, "a course of antibiotics clears it");
            StringAssert.Contains("None of your wounds is infected", s.TreatProblem(Index(s, cut), Give(s, "antibiotics")));

            // A badly infected wound shows, and a scalpel drains it: it bleeds again.
            cut.Infection = 60f;
            cut.ExaminedHours = 0f;
            Assert.IsTrue(WoundRules.InfectionKnown(cut));
            Assert.IsTrue(Treat(s, cut, "scalpel").Ok);
            Assert.AreEqual(60f - WoundRules.LanceClears, cut.Infection, 1e-3);
            Assert.IsTrue(cut.Bleeding, "lanced, it bleeds again");
            Give(s, "bandage");
            Assert.IsTrue(Treat(s, cut, "bandage").Ok);

            // A wound cleaned and dressed does not go bad while the dressing is fresh.
            Wound scratch = WoundRules.Inflict(s.Player.Vitals, WoundKind.Scratch, "right forearm");
            Give(s, "alcohol_wipes");
            Assert.IsTrue(Treat(s, scratch, "alcohol_wipes").Ok);
            Give(s, "bandaid");
            Assert.IsTrue(Treat(s, scratch, "bandaid").Ok);
            Hours(s, 2);
            Assert.AreEqual(0f, scratch.Infection, 1e-3);
            Assert.Less(scratch.Severity, WoundRules.StartSeverity(WoundKind.Scratch));
        }

        /// <summary>Lets hours pass over a wound by the rules alone, tended by <paramref name="care"/> as they go; the hour it healed, or -1.</summary>
        private static float HealedAfter(SurvivalState v, Wound w, float hours, System.Action<float> care = null, float dirt = 1f)
        {
            const float Step = 0.05f;
            for (int i = 0; i * Step < hours; i++)
            {
                care?.Invoke(i * Step);
                WoundRules.Tick(v, Step, out _, dirt);
                if (!v.Wounds.Contains(w)) return (i + 1) * Step;
            }
            return -1f;
        }

        [Test]
        public void ACleanCut_DressedSoon_JustHeals()
        {
            foreach (double delay in new[] { 0.0, 1.0 })
            {
                GameSession s = Patient();
                SurvivalState v = s.Player.Vitals;
                Wound cut = WoundRules.Inflict(v, WoundKind.Cut, "left forearm");
                Hours(s, delay);
                Give(s, "bandage");
                Assert.IsTrue(Treat(s, cut, "bandage").Ok);
                v.Health = 60f;
                for (int h = 0; h < 11; h++)
                {
                    Hours(s, 1);
                    v.Hunger = v.Thirst = 100f;
                    Assert.AreEqual(0f, v.Sickness, $"no fever, {h + 1} h after dressing it");
                    Assert.IsFalse(WoundRules.IsInfected(v));
                }
                CollectionAssert.DoesNotContain(v.Wounds, cut, $"dressed after {delay} h it has closed before the next morning");
                Assert.Greater(v.Health, 80f, "and nothing kept health from coming back meanwhile");
            }
        }

        [Test]
        public void AWoundLeftOpen_OrUnderADirtyDressing_OrTooDeep_GoesBad()
        {
            // A scratch may be left alone.
            var v = new SurvivalState();
            Assert.Greater(HealedAfter(v, WoundRules.Inflict(v, WoundKind.Scratch, "neck"), 4f), 0f);

            foreach (WoundKind kind in new[] { WoundKind.Cut, WoundKind.Deep, WoundKind.Bite })
            {
                v = new SurvivalState();
                Wound open = WoundRules.Inflict(v, kind, "left calf");
                open.Bleeding = false;
                Assert.AreEqual(-1f, HealedAfter(v, open, 12f), kind + " left open");
                Assert.IsTrue(WoundRules.InfectionKnown(open), kind + " shows within half a day");
                Assert.Greater(v.Sickness, 0f);
            }

            v = new SurvivalState();
            Wound cut = WoundRules.Inflict(v, WoundKind.Cut, "left calf");
            WoundRules.Apply(v, cut, WoundRules.Dress, null);
            cut.DressingHours = WoundRules.DressingLifeHours;
            Assert.IsTrue(WoundRules.GoingBad(cut));
            Assert.AreEqual("a dirty dressing", WoundRules.Status(v));
            Assert.AreEqual(-1f, HealedAfter(v, cut, 12f), "a dirty dressing keeps nothing out");

            // A gash and a bite take longer to close than a dressing keeps clean.
            foreach (WoundKind kind in new[] { WoundKind.Deep, WoundKind.Bite })
            {
                v = new SurvivalState();
                Wound w = WoundRules.Inflict(v, kind, "left calf");
                WoundRules.Apply(v, w, WoundRules.Dress, null);
                Assert.AreEqual(-1f, HealedAfter(v, w, 11f), kind.ToString());
                Assert.Less(w.Infection, WoundRules.Established, kind + ": there is most of a day to see to it");
                HealedAfter(v, w, 6f);
                Assert.IsTrue(WoundRules.InfectionKnown(w), kind + " dressed and forgotten");
            }

            // Filth gives a cut less time than a clean survivor has.
            v = new SurvivalState();
            cut = WoundRules.Inflict(v, WoundKind.Cut, "left calf");
            Assert.AreEqual(-1f, HealedAfter(v, cut, 24f, t => { if (t >= 1.5f && !cut.Dressed) WoundRules.Apply(v, cut, WoundRules.Dress, null); }, 1.5f));
        }

        [Test]
        public void CleaningAWound_IsWorthIt()
        {
            FirstAidStats bottle = TestSupport.Content.Items.Get("disinfectant").FirstAid;
            foreach (WoundKind kind in new[] { WoundKind.Deep, WoundKind.Bite })
            {
                // Cleaned and dressed, and seen to again whenever the dressing is dirty.
                var v = new SurvivalState();
                Wound w = WoundRules.Inflict(v, kind, "right forearm");
                float healed = HealedAfter(v, w, 72f, t =>
                {
                    if (w.Dressed && !WoundRules.DressingDirty(w)) return;
                    if (w.Dressed) WoundRules.Apply(v, w, WoundRules.CutDressing, null);
                    WoundRules.Apply(v, w, WoundRules.Disinfect, bottle);
                    WoundRules.Apply(v, w, WoundRules.Dress, null);
                });
                Assert.Greater(healed, 0f, kind + " heals when it is kept clean");
                Assert.AreEqual(0f, v.Sickness);
            }

            // The day an infection shows, anything that cleans turns it back.
            foreach (ItemDefinition item in TestSupport.Content.Items.All)
            {
                FirstAidStats aid = item.FirstAid;
                if (aid == null || (aid.Act != WoundRules.Disinfect && !aid.Cleans)) continue;
                var v = new SurvivalState();
                Wound w = WoundRules.Inflict(v, WoundKind.Cut, "right forearm");
                w.Bleeding = false;
                w.Infection = WoundRules.InfectionShows + 1f;
                Assert.IsTrue(WoundRules.InfectionKnown(w));
                WoundRules.Apply(v, w, aid.Act, aid);
                if (!w.Dressed) WoundRules.Apply(v, w, WoundRules.Dress, null);
                Assert.Greater(HealedAfter(v, w, 24f), 0f, item.Id);
            }
        }

        [Test]
        public void ABadWound_IsSeenInTime()
        {
            GameSession s = Patient();
            SurvivalState v = s.Player.Vitals;
            int Icon() => ConditionIcons.Level(ConditionIcon.BadWound, s.Player, s.World.Settings, 0f);
            var told = new List<string>();
            s.Events.Subscribe<Afterfall.Domain.Events.Notification>(n => { if (n.Message.Contains("infected")) told.Add(n.Message); });
            Wound cut = WoundRules.Inflict(v, WoundKind.Cut, "left calf");
            cut.Bleeding = false;
            Hours(s, 1);
            Assert.AreEqual(0, Icon());
            Hours(s, 1.3);
            Assert.AreEqual(1, Icon(), "it does not close");
            Assert.IsEmpty(told);
            float health = v.Health;
            Hours(s, 3);
            Assert.AreEqual(2, Icon(), "it shows");
            Assert.AreEqual(1, told.Count, "and is said once");
            Assert.Greater(v.Health, health - 5f, "long before it has done harm");

            cut.Infection = 0f;
            Assert.AreEqual(0, Icon());
            cut.Dressed = true;
            cut.DressingHours = WoundRules.DressingLifeHours;
            Assert.AreEqual(1, Icon(), "a dirty dressing");
            Assert.IsTrue(WoundRules.NeedsCare(v));
        }

        [Test]
        public void ABrokenLeg_Slows_UntilSplinted_AndKnits()
        {
            GameSession s = Patient();
            Wound leg = s.Injure(WoundKind.Fracture, "left leg", "The crash leaves");
            Assert.AreEqual(WoundRules.LegBroken, WoundRules.SpeedFactor(s.Player.Vitals), 1e-3);
            Assert.Less(s.SpeedMultiplier, 0.61f, "the survivor limps");
            Give(s, "bandage");
            StringAssert.Contains("splint", s.TreatProblem(Index(s, leg), Slot(s, "bandage")));
            Give(s, "tongue_depressor");
            StringAssert.Contains("hand or a wrist", s.TreatProblem(Index(s, leg), Slot(s, "tongue_depressor")));
            Give(s, "splint");
            Assert.IsTrue(Treat(s, leg, "splint").Ok);
            Assert.AreEqual(WoundRules.LegSplinted, WoundRules.SpeedFactor(s.Player.Vitals), 1e-3);
            Hours(s, 10);
            Assert.AreEqual(100f - 10f * WoundRules.HealPerHour(WoundKind.Fracture), leg.Severity, 1f, "it knits slowly");

            Wound hand = WoundRules.Inflict(s.Player.Vitals, WoundKind.Fracture, "right hand");
            Assert.AreEqual(WoundRules.ArmBroken, WoundRules.SwingCostFactor(s.Player.Vitals), 1e-3, "every swing costs twice the stamina");
            Assert.IsTrue(Treat(s, hand, "tongue_depressor").Ok, "a tongue depressor splints a hand");
            Assert.AreEqual(WoundRules.ArmSplinted, WoundRules.SwingCostFactor(s.Player.Vitals), 1e-3);
        }

        [Test]
        public void ADirtyDressing_IsCutOff_WithScissorsOrAKnife_BeforeANewOne()
        {
            GameSession s = Patient();
            // A gash: a cut dressed at once has closed before its dressing is dirty.
            Wound gash = WoundRules.Inflict(s.Player.Vitals, WoundKind.Deep, "left shoulder");
            Give(s, "bandage", 2);
            Assert.IsTrue(Treat(s, gash, "bandage").Ok);
            Hours(s, WoundRules.DressingLifeHours + 0.5);
            StringAssert.Contains("dressing dirty", WoundRules.Describe(gash));
            StringAssert.Contains("Cut the dirty dressing off", s.TreatProblem(Index(s, gash), Slot(s, "bandage")));
            Give(s, "scissors_blunt_medical");
            int scissors = Slot(s, "scissors_blunt_medical");
            Assert.IsTrue(s.TreatWound(Index(s, gash), scissors).Ok);
            Assert.IsFalse(gash.Dressed);
            StringAssert.Contains("no dressing", s.TreatProblem(Index(s, gash), scissors));
            Assert.IsTrue(Treat(s, gash, "bandage").Ok, "a fresh dressing goes on");
            // Any knife cuts a dressing off as well.
            gash.DressingHours = WoundRules.DressingLifeHours + 1f;
            s.Player.Inventory.ClearAll();
            Give(s, "bandage");
            int knife = Give(s, "kitchen_knife");
            Assert.IsTrue(s.TreatWound(Index(s, gash), knife).Ok, "a knife cuts the dressing off");
            Assert.IsTrue(Treat(s, gash, "bandage").Ok);
        }

        [Test]
        public void Wounds_AreKeptInTheSave_AndHealOnWaking()
        {
            GameSession s = Patient();
            Wound a = WoundRules.Inflict(s.Player.Vitals, WoundKind.Deep, "neck");
            a.Dressed = true;
            a.DressingHours = 3f;
            a.Infection = 12f;
            WoundRules.Inflict(s.Player.Vitals, WoundKind.Fracture, "right leg").Splinted = true;
            string text = SaveSerializer.Serialize(s.World, "t", 1);
            WorldState l = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            List<Wound> back = l.Player.Vitals.Wounds;
            Assert.AreEqual(2, back.Count);
            Assert.AreEqual(WoundKind.Deep, back[0].Kind);
            Assert.AreEqual("neck", back[0].Place);
            Assert.IsTrue(back[0].Dressed && back[0].Bleeding);
            Assert.AreEqual(12f, back[0].Infection, 1e-3);
            Assert.IsTrue(back[1].Splinted);

            // Bleeding to death is named as such; waking up again starts unhurt.
            s.Player.Vitals.Health = 0.5f;
            Hours(s, 0.5);
            Assert.IsTrue(s.Player.Vitals.IsDead);
            s.Player.Vitals.ResetForRespawn();
            Assert.AreEqual(0, s.Player.Vitals.Wounds.Count);
        }
    }
}
