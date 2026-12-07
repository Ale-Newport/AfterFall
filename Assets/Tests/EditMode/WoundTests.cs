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
            Hours(s, 2);
            Assert.Greater(cut.Infection, 5f, "left open and dirty, it goes bad");
            Assert.IsFalse(WoundRules.InfectionKnown(cut), "not showing yet");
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
            Wound cut = WoundRules.Inflict(s.Player.Vitals, WoundKind.Cut, "left shoulder");
            Give(s, "bandage", 2);
            Assert.IsTrue(Treat(s, cut, "bandage").Ok);
            Hours(s, WoundRules.DressingLifeHours + 0.5);
            StringAssert.Contains("dressing dirty", WoundRules.Describe(cut));
            StringAssert.Contains("Cut the dirty dressing off", s.TreatProblem(Index(s, cut), Slot(s, "bandage")));
            Give(s, "scissors_blunt_medical");
            int scissors = Slot(s, "scissors_blunt_medical");
            Assert.IsTrue(s.TreatWound(Index(s, cut), scissors).Ok);
            Assert.IsFalse(cut.Dressed);
            StringAssert.Contains("no dressing", s.TreatProblem(Index(s, cut), scissors));
            Assert.IsTrue(Treat(s, cut, "bandage").Ok, "a fresh dressing goes on");
            // Any knife cuts a dressing off as well.
            cut.DressingHours = WoundRules.DressingLifeHours + 1f;
            s.Player.Inventory.ClearAll();
            Give(s, "bandage");
            int knife = Give(s, "kitchen_knife");
            Assert.IsTrue(s.TreatWound(Index(s, cut), knife).Ok, "a knife cuts the dressing off");
            Assert.IsTrue(Treat(s, cut, "bandage").Ok);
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
