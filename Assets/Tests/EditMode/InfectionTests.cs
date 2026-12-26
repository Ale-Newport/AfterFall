using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The infected's blows by body part and clothing, the infection's days, what antibiotics do, and the survivor who rises
    /// again with everything they carried.
    /// </summary>
    public sealed class InfectionTests
    {
        private static Dictionary<WoundKind, int> Blows(Inventory worn, int n = 3000)
        {
            DeterministicRandom rng = DeterministicRandom.Derive(9, "blows");
            var counts = new Dictionary<WoundKind, int>();
            for (int i = 0; i < n; i++)
            {
                var v = new SurvivalState();
                Wound w = InfectionRules.Strike(v, worn, TestSupport.Content.Items, 12f, 1f, rng);
                if (w != null) counts[w.Kind] = counts.TryGetValue(w.Kind, out int c) ? c + 1 : 1;
            }
            return counts;
        }

        private static GameSession Bitten(float hours = 0f, int seed = 12345)
        {
            GameSession s = ConditionTests.Calm(seed);
            InfectionRules.Infect(s.Player.EnsureCondition());
            s.Player.Condition.InfectedHours = hours;
            return s;
        }

        [Test]
        public void ClothingOverThePart_StopsBitesAndScratches()
        {
            Dictionary<WoundKind, int> bare = Blows(null);
            Assert.That(bare[WoundKind.Bite], Is.InRange(260, 460), "about one blow in eight bites bare skin");
            Assert.Greater(bare[WoundKind.Scratch], 0);
            GameSession s = ConditionTests.Calm();
            // Everything that can be worn against teeth, one garment to a slot.
            var slots = new HashSet<EquipSlot>();
            foreach (ItemDefinition d in s.Content.Items.All.Where(d => d.Wear != null && d.Wear.Covers != null && d.Wear.Bite > 0).OrderByDescending(d => d.Wear.Bite * d.Wear.Covers.Length))
            {
                if (!slots.Add(d.Wear.Slot)) continue;
                s.Player.Inventory.ClearAll();
                if (s.Player.Inventory.TryAdd(d.Id, 1)) s.Wear(0);
            }
            Assert.Greater(Enumerable.Range(0, s.Worn.SlotCount).Count(i => !s.Worn.GetSlot(i).IsEmpty), 2);
            Dictionary<WoundKind, int> armoured = Blows(s.Worn);
            Assert.Less(armoured.TryGetValue(WoundKind.Bite, out int bites) ? bites : 0, bare[WoundKind.Bite] * 0.6f);
            Assert.Less(armoured.Values.Sum(), bare.Values.Sum());
            WearRules.Cover(s.Worn, s.Content.Items, "no such part", out float scratch, out float bite);
            Assert.AreEqual(0f, scratch);
            Assert.AreEqual(0f, bite);
        }

        [Test]
        public void ABite_InfectsOnlyWhenTheGameSaysSo()
        {
            var bite = new Wound { Kind = WoundKind.Bite };
            var scratch = new Wound { Kind = WoundKind.Scratch };
            DeterministicRandom rng = DeterministicRandom.Derive(3, "carries");
            Assert.IsFalse(InfectionRules.Carries(bite, InfectionMode.Off, rng));
            Assert.IsTrue(InfectionRules.Carries(bite, InfectionMode.Bites, rng));
            Assert.IsFalse(InfectionRules.Carries(null, InfectionMode.Bites, rng));
            for (int i = 0; i < 200; i++) Assert.IsFalse(InfectionRules.Carries(scratch, InfectionMode.Bites, rng));
            int carried = 0;
            for (int i = 0; i < 2000; i++) carried += InfectionRules.Carries(scratch, InfectionMode.BitesAndScratches, rng) ? 1 : 0;
            Assert.That(carried, Is.InRange(90, 200));
        }

        [Test]
        public void ABlow_CanBite_AndTheSurvivorIsTold()
        {
            GameSession s = ConditionTests.Calm();
            string told = null;
            s.Events.Subscribe<Notification>(n => { if (n.Message.Contains("bitten")) told = n.Message; });
            for (int i = 0; i < 200 && !s.Wounds.Any(w => w.Kind == WoundKind.Bite); i++)
            {
                s.Player.Vitals.Wounds.Clear();
                s.WoundFromAttack(12f);
            }
            Assert.IsTrue(s.Wounds.Any(w => w.Kind == WoundKind.Bite && w.Bleeding));
            Assert.IsNotNull(told);
            Assert.AreEqual(InfectionStage.Hidden, s.Infection);
            Assert.AreEqual(0, ConditionIcons.Level(ConditionIcon.Infection, s.Player, s.World.Settings, 0f), "nothing shows at first");
        }

        [Test]
        public void TurningTheInfectionOff_EndsIt()
        {
            GameSession s = ConditionTests.Calm(3);
            s.World.Settings.Infection = InfectionMode.Bites;
            InfectionRules.Infect(s.Player.EnsureCondition());
            s.Player.Condition.InfectedHours = 40f;
            TestSupport.Run(s, 1);
            Assert.AreEqual(InfectionStage.Fever, s.Infection);
            s.World.Settings.Infection = InfectionMode.Off;
            TestSupport.Run(s, 1);
            Assert.AreEqual(InfectionStage.None, s.Infection);
            Assert.IsFalse(s.Player.Vitals.IsDead);
        }

        [Test]
        public void TheInfection_RunsThroughItsStages_AndKills()
        {
            GameSession s = Bitten();
            var stages = new List<InfectionStage> { s.Infection };
            for (int hour = 0; hour < 80 && !s.Player.Vitals.IsDead; hour++)
            {
                ConditionTests.Hours(s, 1);
                if (s.Player.Vitals.IsDead) break;
                if (stages[stages.Count - 1] != s.Infection) stages.Add(s.Infection);
                if (s.Infection < InfectionStage.Dying) s.Player.Vitals.Health = 100f;
                if (s.Asleep) s.WakeUp("", false);
            }
            CollectionAssert.AreEqual(new[] { InfectionStage.Hidden, InfectionStage.Queasy, InfectionStage.Fever, InfectionStage.Dying }, stages);
            Assert.IsTrue(s.Player.Vitals.IsDead);
            Assert.AreEqual(1, s.World.Turned.Count, "and what it leaves rises");
        }

        [Test]
        public void Antibiotics_HoldItOnce_AndDoNotCureIt()
        {
            var c = new ConditionState();
            Assert.IsFalse(InfectionRules.Hold(c), "nothing to hold");
            InfectionRules.Infect(c);
            c.InfectedHours = 20f;
            var v = new SurvivalState();
            Assert.IsTrue(InfectionRules.Hold(c));
            InfectionRules.Tick(c, v, InfectionRules.AntibioticHours);
            Assert.AreEqual(20f, c.InfectedHours, 0.01f);
            InfectionRules.Tick(c, v, 2f);
            Assert.AreEqual(22f, c.InfectedHours, 0.01f);
            Assert.IsFalse(InfectionRules.Hold(c), "once");
            Assert.IsTrue(c.Infected);

            // Taken from the backpack they work without any wound that has gone bad.
            GameSession s = ConditionTests.Calm();
            InfectionRules.Infect(s.Player.EnsureCondition());
            s.Player.Condition.InfectedHours = 20f;
            Assert.IsTrue(s.Player.Inventory.TryAdd("antibiotics", 2));
            Assert.IsEmpty(s.Wounds);
            OpResult taken = s.UseItem(ConditionTests.SlotOf(s, "antibiotics"));
            Assert.IsTrue(taken.Ok, taken.Message);
            StringAssert.Contains("held for 12 hours", taken.Message);
            Assert.AreEqual(1, s.Player.Inventory.Count("antibiotics"));
            Assert.IsTrue(s.Player.Condition.InfectionTreated);
        }

        [Test]
        public void WhoeverDiesInfected_RisesWithTheirBelongings_AndNothingIsLost()
        {
            GameSession s = Bitten(30f);
            s.Player.Inventory.TryAdd("planks", 7);
            s.Player.Inventory.TryAdd("bandage", 3);
            Vec3 at = s.Player.Position;
            SurvivorTurned turned = null;
            s.Events.Subscribe<SurvivorTurned>(t => turned = t);
            bool said = false;
            s.Events.Subscribe<PlayerDied>(e => said = e.Turned);
            int drops = s.World.Drops.Count;
            s.DamagePlayer(1000f, "a test");
            Assert.IsNotNull(turned);
            Assert.AreEqual(drops, s.World.Drops.Count, "no pile: they carry it");
            Assert.IsTrue(said, "the page of the death says who has the belongings");
            TurnedSurvivor risen = s.World.Turned.Single();
            Assert.AreEqual(7, risen.Belongings.Count("planks"));
            Assert.AreEqual(3, risen.Belongings.Count("bandage"));
            Assert.IsTrue(s.World.CarriesBelongings(risen.ZombieId));
            Assert.Less(Vec3.Distance(s.World.Zombies[risen.ZombieId].Position, at), 1f);

            GameSession back = ConditionTests.Reload(s);
            risen = back.World.Turned.Single();
            Assert.AreEqual(7, risen.Belongings.Count("planks"), "kept in the save");
            back.Threats.SpawningEnabled = false;
            TestSupport.Run(back, 1);
            Assert.AreSame(risen, back.World.Turned.Single(), "a game loaded while dead raises nobody twice");
            InfectedPlaced placed = null;
            back.Events.Subscribe<InfectedPlaced>(e => placed = e);
            back.Respawn();
            Assert.AreEqual(risen.ZombieId, placed?.ZombieId, "its body is told to follow");
            Assert.IsFalse(back.Player.Condition.Infected, "waking is a fresh start");
            Assert.Greater(Vec3.Distance(back.World.Zombies[risen.ZombieId].Position, back.Player.Position), GameSession.TurnedFromSpawn - 1f, "never beside where one wakes");
            back.World.Zombies[risen.ZombieId].Mode = ZombieMode.Idle;
            back.Zombies.Damage(risen.ZombieId, 10000f, back.Player.Position);
            Assert.IsEmpty(back.World.Turned);
            WorldDrop pile = back.World.Drops.Values.Single(d => d.IsBelongings);
            Assert.AreEqual(7, pile.Contents.Count("planks"));
            Assert.AreEqual(3, pile.Contents.Count("bandage"));
        }

        [Test]
        public void TheRisen_NeverDespawn_WithTheBelongings()
        {
            GameSession s = Bitten(30f);
            s.Player.Inventory.TryAdd("planks", 2);
            s.DamagePlayer(1000f, "a test");
            EntityId id = s.World.Turned[0].ZombieId;
            s.Respawn();
            s.World.Zombies[id].Position = s.Player.Position + new Vec3(400f, 0f, 0f);
            s.Threats.SpawningEnabled = true;
            TestSupport.Run(s, 12, 0.25);
            Assert.IsTrue(s.World.Zombies.ContainsKey(id));
            // Even if something takes it out of the world, what it carried stays.
            s.World.Zombies.Remove(id);
            TestSupport.Run(s, 1, 0.25);
            Assert.IsEmpty(s.World.Turned);
            Assert.AreEqual(2, s.World.Drops.Values.Where(d => d.IsBelongings).Sum(d => d.Contents.Count("planks")));
        }

        [Test]
        public void AnOrdinaryDeath_StillLeavesThePile()
        {
            GameSession s = ConditionTests.Calm();
            s.Player.Inventory.TryAdd("planks", 4);
            s.DamagePlayer(1000f, "a test");
            Assert.IsEmpty(s.World.Turned);
            Assert.AreEqual(4, s.World.Drops.Values.Single(d => d.IsBelongings).Contents.Count("planks"));
        }

        [Test]
        public void ABite_IsLeftOpen_AndDressed()
        {
            GameSession s = ConditionTests.Calm();
            Wound w = WoundRules.Inflict(s.Player.Vitals, WoundKind.Bite, "left forearm");
            Assert.IsTrue(w.Bleeding);
            StringAssert.Contains("Bite on the left forearm", WoundRules.Describe(w));
            Assert.IsTrue(s.Player.Inventory.TryAdd("bandage", 1));
            Assert.IsTrue(s.TreatWound(0, ConditionTests.SlotOf(s, "bandage")).Ok);
            Assert.IsTrue(w.Dressed);
        }
    }
}
