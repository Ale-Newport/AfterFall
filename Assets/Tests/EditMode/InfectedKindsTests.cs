using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The uncommon infected: when and where they turn up, what each does, and what works against it.</summary>
    public class InfectedKindsTests
    {
        private static ZombieArchetype Kind(string id) => TestSupport.Content.Archetype(id);

        private static GameSession Midday(int seed)
        {
            GameSession s = CorpseTests.Session(seed);
            // Noon of the third day.
            s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 2.2);
            return s;
        }

        private static HitImpact Blow(HitKind kind, HitZone zone = HitZone.Torso) => new HitImpact { Kind = kind, Zone = zone, ByPlayer = true };

        [Test]
        public void TheHelpTellsOfThemOnlyWhereTheyAre()
        {
            GameSession s = CorpseTests.Session(9320);
            s.World.Settings.UncommonInfected = true;
            string with = HelpGuide.Text(s);
            foreach (string kind in new[] { "crawler", "bloated", "screamer", "armoured" }) StringAssert.Contains(kind, with);
            s.World.Settings.UncommonInfected = false;
            string without = HelpGuide.Text(s);
            foreach (string kind in new[] { "crawler", "bloated", "screamer", "armoured", "third day" }) StringAssert.DoesNotContain(kind, without);
            StringAssert.Contains("Night is dangerous", without);
            StringAssert.Contains("The dead stay where they fall", without);
            StringAssert.Contains("crawler", HelpGuide.Text(null), "From the main menu it speaks of any game");
        }

        // ------------------------------------------------------------------ who, where and when

        [Test]
        public void NoneInTheFirstTwoDays_AndFewEver()
        {
            foreach (string place in new[] { "town", "medical", "service", "office", "shop", "work", "farm", "wild" })
                foreach (string station in new[] { "", InfectedKinds.Police, InfectedKinds.Soldier, InfectedKinds.Fire })
                    for (double day = 0.0; day < 40.0; day += 0.5)
                    {
                        float sum = InfectedKinds.All.Sum(k => InfectedKinds.Share(k, place, station, day));
                        if (day < InfectedKinds.FirstDay) Assert.AreEqual(0f, sum, $"day {day}");
                        Assert.LessOrEqual(sum, station.Length > 0 ? InfectedKinds.MostAtStation : InfectedKinds.MostShare + 1e-4f, $"{place} {station} day {day}");
                    }
            Assert.Greater(InfectedKinds.Share(InfectedKinds.Bloated, "medical", "", 12), InfectedKinds.Share(InfectedKinds.Bloated, "town", "", 12));
            Assert.Greater(InfectedKinds.Share(InfectedKinds.Police, "service", InfectedKinds.Police, 5), 0.2f);
            Assert.AreEqual(0f, InfectedKinds.Share(InfectedKinds.Soldier, "wild", "", 20), "no soldiers in the woods for no reason");
            Assert.Greater(InfectedKinds.Share(InfectedKinds.Crawler, "town", "", 10), InfectedKinds.Share(InfectedKinds.Crawler, "town", "", 2));
        }

        [Test]
        public void AKind_FollowsTheRoll_AndIsTheSameForOneId()
        {
            GameSession s = Midday(9301);
            WorldState w = s.World;
            w.Clock.Advance(w.Clock.DayLengthSeconds * 10);
            Assert.IsTrue(w.Settings.UncommonInfected, "a new game has them");
            var seen = new Dictionary<string, int>();
            const int count = 4000;
            for (int i = 0; i < count; i++)
            {
                string kind = InfectedKinds.Choose(w, new EntityId(100000 + i), s.Player.Position, false);
                Assert.AreEqual(kind, InfectedKinds.Choose(w, new EntityId(100000 + i), s.Player.Position, false));
                Assert.AreNotEqual(InfectedKinds.Crawler, InfectedKinds.Choose(w, new EntityId(100000 + i), s.Player.Position, true), "no crawler goes with a group");
                seen[kind] = seen.TryGetValue(kind, out int n) ? n + 1 : 1;
            }
            Assert.Less(count - seen[""], count * (InfectedKinds.MostShare + 0.02f));
            Assert.Greater(seen[InfectedKinds.Crawler], 0);
            Assert.Greater(seen[InfectedKinds.Bloated], 0);

            // One screamer after another, but never more than two at once.
            var screamer = new EntityId(0);
            for (int i = 0; i < 40000 && !screamer.IsValid; i++)
                if (InfectedKinds.Choose(w, new EntityId(100000 + i), s.Player.Position, false) == InfectedKinds.Screamer) screamer = new EntityId(100000 + i);
            Assert.IsTrue(screamer.IsValid);
            for (int i = 0; i < InfectedKinds.MostAtOnce(InfectedKinds.Screamer); i++) CorpseTests.Facing(s, 90f, InfectedKinds.Screamer);
            Assert.AreEqual("", InfectedKinds.Choose(w, screamer, s.Player.Position, false));

            w.Settings.UncommonInfected = false;
            for (int i = 0; i < count; i++) Assert.AreEqual("", InfectedKinds.Choose(w, new EntityId(100000 + i), s.Player.Position, false));
        }

        [Test]
        public void OlderGames_KeepTheTwoKindsTheyWereMadeWith()
        {
            Assert.IsFalse(new GameSettings().UncommonInfected);
            foreach (DifficultyPreset p in Enum.GetValues(typeof(DifficultyPreset))) Assert.IsTrue(GameSettings.FromPreset(p).UncommonInfected, p.ToString());
        }

        [Test]
        public void EveryKind_SaysWhatItIs_OnlyTheFirstTime()
        {
            foreach (string kind in InfectedKinds.All)
            {
                Assert.AreEqual(kind, Kind(kind).Id);
                Assert.Greater(Kind(kind).Hint.Length, 30, kind);
                if (Kind(kind).Gear.Length > 0) Assert.IsTrue(TestSupport.Content.LootTables.ContainsKey(Kind(kind).Gear), kind);
            }
            GameSession s = Midday(9302);
            var told = new List<string>();
            s.Events.Subscribe<Notification>(n => told.Add(n.Message));
            string hint = Kind(InfectedKinds.Bloated).Hint;
            CorpseTests.Facing(s, 60f, InfectedKinds.Bloated);
            TestSupport.Run(s, 0.5, 0.1);
            Assert.IsFalse(told.Contains(hint), "too far off to see what it is");
            CorpseTests.Facing(s, 18f, InfectedKinds.Bloated);
            TestSupport.Run(s, 0.5, 0.1);
            CorpseTests.Facing(s, 16f, InfectedKinds.Bloated);
            TestSupport.Run(s, 0.5, 0.1);
            Assert.AreEqual(1, told.Count(t => t == hint));
            GameSession again = CorpseTests.Reload(s);
            Assert.IsTrue(again.World.KindsMet.SetEquals(new[] { InfectedKinds.Bloated }));
        }

        // ------------------------------------------------------------------ armour

        [Test]
        public void Armour_TakesBlowsToTheTrunkAndHead_ButNotTheLegsOrOneOnTheGround()
        {
            GameSession s = Midday(9303);
            foreach (string kind in new[] { InfectedKinds.Police, InfectedKinds.Soldier, InfectedKinds.Fire })
            {
                ZombieArchetype a = Kind(kind);
                float Harm(HitImpact impact, float down = 0f)
                {
                    ZombieState z = CorpseTests.Facing(s, 2f, kind);
                    z.Health = 1000f;
                    z.Down = down;
                    s.Zombies.Damage(z.Id, 10f, s.Player.Position, impact);
                    s.World.Zombies.Remove(z.Id);
                    return 1000f - z.Health;
                }
                Assert.AreEqual(10f * (1f - a.BodyArmour), Harm(Blow(HitKind.Blunt)), 0.01f, kind);
                Assert.AreEqual(10f * (1f - a.HeadArmour), Harm(Blow(HitKind.Shot, HitZone.Head)), 0.01f, kind);
                Assert.AreEqual(10f, Harm(Blow(HitKind.Shot, HitZone.Legs)), 0.01f, kind);
                Assert.AreEqual(10f, Harm(Blow(HitKind.Blade), 2f), 0.01f, "on the ground the gaps are found");
                Assert.AreEqual(10f, Harm(Blow(HitKind.Stomp), 2f), 0.01f);
                Assert.AreEqual(10f, Harm(Blow(HitKind.Blast)), 0.01f);
                Assert.AreEqual(10f, Harm(new HitImpact { Kind = HitKind.Blunt, RunOver = true }), 0.01f);
                Assert.AreEqual(10f, Harm(new HitImpact { Kind = HitKind.Blade, Critical = true }), 0.01f, "a takedown goes in under the helmet");
            }
            ZombieState plain = CorpseTests.Facing(s, 2f);
            var struck = new List<InfectedStruck>();
            s.Events.Subscribe<InfectedStruck>(struck.Add);
            s.Zombies.Damage(plain.Id, 10f, s.Player.Position, Blow(HitKind.Blunt));
            s.Zombies.Damage(CorpseTests.Facing(s, 2f, InfectedKinds.Police).Id, 10f, s.Player.Position, Blow(HitKind.Blunt));
            Assert.IsFalse(struck[0].Impact.Glanced);
            Assert.IsTrue(struck[1].Impact.Glanced);
        }

        [Test]
        public void AnArmouredBody_StillWearsItsGear()
        {
            GameSession s = Midday(9304);
            foreach ((string kind, string item) in new[] { (InfectedKinds.Police, "vest_bullet_police"), (InfectedKinds.Soldier, "vest_bullet_army"), (InfectedKinds.Fire, "jacket_fireman") })
            {
                ZombieState z = CorpseTests.Facing(s, 1.2f, kind);
                Assert.IsTrue(s.Zombies.Damage(z.Id, 1000f, s.Player.Position, Blow(HitKind.Blunt)));
                TestSupport.Run(s, CorpseRules.SettleSeconds + 0.3, 0.1);
                Assert.AreEqual(kind, s.World.Corpses[z.Id].Kind);
                for (int i = 0; i < 40 && !s.World.Corpses[z.Id].Searched; i++) s.SearchBody(z.Id, 0.1f);
                Assert.Greater(s.World.Corpses[z.Id].Contents.Count(item), 0, kind);
                s.World.RemoveCorpse(z.Id);
            }
        }

        // ------------------------------------------------------------------ crawlers

        [Test]
        public void ACrawler_IsStampedOn_NeverKnockedDownOrTakenFromBehind()
        {
            GameSession s = Midday(9305);
            ZombieState z = CorpseTests.Facing(s, 1.2f, InfectedKinds.Crawler);
            Assert.IsTrue(s.Zombies.LiesLow(z));
            Assert.IsFalse(z.IsDown);
            s.Zombies.Push(z.Id, s.Player.Position, new HitImpact { Kind = HitKind.Shove, KnockdownChance = 1f, Force = 2f });
            Assert.IsFalse(z.IsDown, "it lies already");
            s.Player.Activity.Crouching = true;
            z.Yaw = 90f;
            z.Mode = ZombieMode.Idle;
            z.Awareness = 0f;
            Assert.IsFalse(s.CanTakeDown(z.Id, out string why));
            StringAssert.Contains("low", why);
            s.Player.Activity.Crouching = false;
            int stomps = 0;
            for (; stomps < 6 && !z.IsDead; stomps++)
            {
                s.Player.NextActionTime = 0.0;
                s.Player.Vitals.Stamina = s.Player.Vitals.MaxStamina;
                Assert.IsTrue(s.Stomp(z.Id).Ok);
            }
            Assert.IsTrue(z.IsDead);
            Assert.LessOrEqual(stomps, 3);
            TestSupport.Run(s, CorpseRules.SettleSeconds + 0.2, 0.1);
            CorpseState c = s.World.Corpses[z.Id];
            Assert.IsTrue(c.OnFace);
            Assert.AreEqual(ZombieSystem.CrawlAhead, Vec3.Distance(c.Position, z.Position), 0.01f, "its feet are behind where it was counted");
        }

        [Test]
        public void ACrawler_IsSlowerThanAWalk()
        {
            Assert.Less(Kind(InfectedKinds.Crawler).ChaseSpeed, 1.2f);
            Assert.Less(Kind(InfectedKinds.Crawler).SightRange, Kind("wanderer").SightRange);
        }

        [Test]
        public void ShotInTheLegs_AWalkerCrawlsOn()
        {
            GameSession s = Midday(9306);
            ZombieState z = CorpseTests.Facing(s, 8f);
            s.Zombies.Damage(z.Id, 10f, s.Player.Position, Blow(HitKind.Shot, HitZone.Legs));
            Assert.AreEqual("wanderer", z.Archetype, "one graze is not enough");
            s.Zombies.Damage(z.Id, 25f, s.Player.Position, Blow(HitKind.Shot, HitZone.Legs));
            Assert.AreEqual(InfectedKinds.Crawler, z.Archetype);
            Assert.IsTrue(z.IsDown && z.FellForward);
            Assert.AreEqual(25f, z.Health, 0.01f);
            Assert.AreEqual(0f, z.Ahead);
            TestSupport.Run(s, ZombieSystem.DownSeconds + 4.0, 0.1);
            Assert.IsFalse(z.IsDown);
            Assert.AreEqual(ZombieSystem.CrawlAhead, z.Ahead, 0.01f);
            Assert.Less(Vec3.Distance(z.Position, s.Player.Position), 8f, "it comes on");

            s.World.Settings.UncommonInfected = false;
            ZombieState y = CorpseTests.Facing(s, 9f);
            s.Zombies.Damage(y.Id, 40f, s.Player.Position, Blow(HitKind.Shot, HitZone.Legs));
            Assert.AreEqual("wanderer", y.Archetype);
        }

        // ------------------------------------------------------------------ screamers

        private static ZombieState Screaming(GameSession s, float distance, out List<InfectedScreamed> heard)
        {
            var list = new List<InfectedScreamed>();
            s.Events.Subscribe<InfectedScreamed>(list.Add);
            ZombieState z = CorpseTests.Facing(s, distance, InfectedKinds.Screamer);
            for (int i = 0; i < 40 && z.ScreamIn <= 0f; i++) TestSupport.Run(s, 0.1, 0.1);
            Assert.Greater(z.ScreamIn, 0f, "it draws breath");
            Assert.AreEqual(1, list.Count);
            Assert.IsFalse(list[0].Out);
            heard = list;
            return z;
        }

        [Test]
        public void AScreamer_DrawsBreath_ThenCallsTheOthers_AndKeepsItsDistance()
        {
            GameSession s = Midday(9307);
            ZombieState z = Screaming(s, 12f, out List<InfectedScreamed> heard);
            Vec3 p = s.Player.Position;
            // One that cannot see the survivor, thirty metres behind it.
            ZombieState other = s.Zombies.Spawn(new Vec3(p.X + 40f, p.Y, p.Z), "wanderer", new DeterministicRandom(2));
            other.Yaw = 90f;
            other.IdleTimer = 1000f;
            TestSupport.Run(s, 1.0, 0.1);
            Assert.AreEqual(1, heard.Count, "not yet");
            Assert.AreEqual(ZombieMode.Idle, other.Mode);
            TestSupport.Run(s, 1.0, 0.1);
            Assert.AreEqual(2, heard.Count);
            Assert.IsTrue(heard[1].Out);
            Assert.AreEqual(ZombieMode.Investigate, other.Mode);
            TestSupport.Run(s, 10.0, 0.1);
            Assert.AreEqual(2, heard.Count, "not again so soon");
            Assert.Greater(Vec3.Distance(z.Position, s.Player.Position), ZombieSystem.BackOff - 1f, "it stays off");
            Assert.Less(ZombieSystem.ScreamRadius, 40f, "it does not empty whole streets as a shot does");
        }

        [Test]
        public void ItsBreathIsNotDrownedByACallOfItsOwn()
        {
            GameSession s = Midday(9312);
            int calls = 0;
            s.Events.Subscribe<InfectedMoaned>(_ => calls++);
            ZombieState z = Screaming(s, 12f, out _);
            TestSupport.Run(s, 1.0, 0.1);
            Assert.AreEqual(0, calls, "the breath is the warning, and it can still be stopped");
            s.Zombies.Damage(z.Id, 1f, s.Player.Position, Blow(HitKind.Thrown));
            TestSupport.Run(s, 2.0, 0.1);
            Assert.AreEqual(0, calls, "who stops it has silenced it");

            // Too far away to scream it calls as they all do.
            GameSession t = Midday(9313);
            t.Events.Subscribe<InfectedMoaned>(_ => calls++);
            z = CorpseTests.Facing(t, ZombieSystem.ScreamRange + 4f, InfectedKinds.Screamer);
            for (int i = 0; i < 20 && calls == 0; i++) TestSupport.Run(t, 0.1, 0.1);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(0f, z.ScreamIn);
        }

        [Test]
        public void ABlow_OrLosingSight_StopsTheScream()
        {
            GameSession s = Midday(9308);
            ZombieState z = Screaming(s, 10f, out List<InfectedScreamed> heard);
            s.Zombies.Damage(z.Id, 1f, s.Player.Position, Blow(HitKind.Thrown));
            Assert.AreEqual(0f, z.ScreamIn);
            TestSupport.Run(s, 3.0, 0.1);
            Assert.AreEqual(1, heard.Count);

            GameSession t = Midday(9309);
            z = Screaming(t, 10f, out heard);
            t.Zombies.Obscured = (a, b) => true;
            TestSupport.Run(t, 3.0, 0.1);
            Assert.AreEqual(1, heard.Count);
            Assert.AreEqual(0f, z.ScreamIn);
        }

        // ------------------------------------------------------------------ bloated ones

        [Test]
        public void ABloatedBody_SwellsFirst_ThenBurstsIntoGasThatPasses()
        {
            GameSession s = Midday(9310);
            var swells = new List<BodySwells>();
            var bursts = new List<BodyBurst>();
            s.Events.Subscribe<BodySwells>(swells.Add);
            s.Events.Subscribe<BodyBurst>(bursts.Add);
            int coughs = 0;
            s.Events.Subscribe<SurvivorCoughs>(_ => coughs++);
            ZombieState z = CorpseTests.Facing(s, 1.4f, InfectedKinds.Bloated);
            float health = s.Player.Vitals.Health, sick = s.Player.Vitals.Sickness;
            Assert.IsTrue(s.Zombies.Damage(z.Id, 1000f, s.Player.Position, Blow(HitKind.Blunt)));
            Assert.AreEqual(1, swells.Count);
            TestSupport.Run(s, GasCloud.SwellSeconds - 0.4, 0.1);
            Assert.AreEqual(0, bursts.Count);
            Assert.AreEqual(health, s.Player.Vitals.Health, 0.05f, "there is time to step back");
            TestSupport.Run(s, 1.0, 0.1);
            Assert.AreEqual(1, bursts.Count);
            Assert.IsTrue(s.InGas);
            Assert.AreEqual(1, coughs, "the first breath of it is heard");
            TestSupport.Run(s, 2.0, 0.1);
            Assert.Less(s.Player.Vitals.Health, health - 3f);
            Assert.Greater(s.Player.Vitals.Sickness, sick + 5f);

            // The same after a reload in the middle of it.
            GameSession t = CorpseTests.Reload(s);
            Assert.AreEqual(1, t.World.GasClouds.Count);
            TestSupport.Run(s, 3.0, 0.1);
            TestSupport.Run(t, 3.0, 0.1);
            Assert.AreEqual(CorpseTests.Payload(s), CorpseTests.Payload(t));
            TestSupport.Run(s, GasCloud.HangSeconds, 0.1);
            Assert.AreEqual(0, s.World.GasClouds.Count);
            Assert.IsFalse(s.InGas);
        }

        [Test]
        public void ABloatedBodyThrownByACar_BurstsWhereItLies()
        {
            GameSession s = Midday(9313);
            ZombieState z = CorpseTests.Facing(s, 1.4f, InfectedKinds.Bloated);
            Vec3 struck = z.Position;
            Assert.IsTrue(s.Zombies.Damage(z.Id, 1000f, s.Player.Position, Blow(HitKind.Blunt)));
            TestSupport.Run(s, 0.4, 0.1);
            // In the air, half way: a save made now goes on the same.
            z.Position = struck + new Vec3(5f, 0f, 0f);
            GameSession t = CorpseTests.Reload(s);
            foreach (GameSession g in new[] { s, t })
            {
                var bursts = new List<BodyBurst>();
                g.Events.Subscribe<BodyBurst>(bursts.Add);
                ZombieState body = g.World.Zombies[z.Id];
                body.Position = struck + new Vec3(10f, 0f, 0f);
                TestSupport.Run(g, GasCloud.SwellSeconds, 0.1);
                Assert.AreEqual(1, bursts.Count);
                Assert.AreEqual(GasCloud.MiddleOf(body), bursts[0].Position);
                Assert.IsTrue(g.GasAt(body.Position));
                Assert.IsFalse(g.GasAt(struck), "Nothing hangs over the place where it was hit");
            }
            Assert.AreEqual(CorpseTests.Payload(s), CorpseTests.Payload(t));
        }

        [Test]
        public void OutOfTheCloud_OrThroughAFilter_TheGasDoesNothing()
        {
            GameSession s = Midday(9311);
            s.World.GasClouds.Add(new GasCloud { Position = s.Player.Position + new Vec3(GasCloud.Radius + 0.5f, 0f, 0f), BurstsIn = 0f });
            float sick = s.Player.Vitals.Sickness;
            TestSupport.Run(s, 1.0, 0.1);
            Assert.IsFalse(s.InGas);
            s.World.GasClouds.Add(new GasCloud { Position = s.Player.Position, BurstsIn = 0f });
            string mask = TestSupport.Content.Items.All.First(MaskRules.IsMask).Id;
            s.Player.Worn.SetSlotRaw(0, new ItemStack(mask, 1));
            Assert.GreaterOrEqual(MaskRules.WornMask(s.Player.Worn, TestSupport.Content.Items, out bool works), 0);
            Assert.IsTrue(works);
            TestSupport.Run(s, 1.0, 0.1);
            Assert.IsFalse(s.InGas);
            Assert.LessOrEqual(s.Player.Vitals.Sickness, sick);
            Assert.Less(MaskRules.FilterLeft(s.Player.Worn.GetSlot(0)), 1f, "the filter takes it");
        }

        [Test]
        public void AKindInTheMiddleOfThings_IsSaved()
        {
            GameSession s = Midday(9312);
            CorpseTests.Facing(s, 20f, InfectedKinds.Crawler);
            ZombieState z = Screaming(s, 11f, out _);
            // The moan it began with has been heard by whoever hears it.
            TestSupport.Run(s, 1.0, 0.1);
            Assert.Greater(z.ScreamIn, 0f);
            GameSession t = CorpseTests.Reload(s);
            Assert.AreEqual(z.ScreamIn, t.World.Zombies[z.Id].ScreamIn);
            TestSupport.Run(s, 5.0, 0.1);
            TestSupport.Run(t, 5.0, 0.1);
            Assert.AreEqual(CorpseTests.Payload(s), CorpseTests.Payload(t));
        }
    }
}
