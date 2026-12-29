using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Fighting: announced blows, staggers and knockdowns, weapon classes, shoves, sneaking up and guns.</summary>
    public class CombatTests
    {
        private static GameSession Session(int seed, bool midday = true)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            // The blows themselves: a steady hand that learns nothing between two of them.
            s.World.Settings.Nerves = false;
            s.World.Settings.XpRate = 0f;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            if (midday) s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 0.2);
            return s;
        }

        /// <summary>An infected <paramref name="distance"/> metres east of the survivor, facing them.</summary>
        private static ZombieState Facing(GameSession s, float distance, string archetype = "wanderer")
        {
            Vec3 p = s.Player.Position;
            ZombieState z = s.Zombies.Spawn(new Vec3(p.X + distance, p.Y, p.Z), archetype, new DeterministicRandom(1));
            z.Yaw = -90f;
            return z;
        }

        private static GameSession Reload(GameSession s)
        {
            WorldState w = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "combat", 0), TestSupport.Content, new List<string>());
            var loaded = new GameSession(TestSupport.Content, w);
            loaded.Threats.SpawningEnabled = s.Threats.SpawningEnabled; // a switch of the tests, not of the save
            return loaded;
        }

        private static string Payload(GameSession s) => Newtonsoft.Json.Linq.JObject.Parse(SaveSerializer.Serialize(s.World, "combat", 0))["payload"]["World"].ToString();

        // ------------------------------------------------------------------ announced blows

        [Test]
        public void ABlow_LandsOnlyAfterTheArmsHaveGoneUp()
        {
            GameSession s = Session(8101);
            ZombieState z = Facing(s, 1.3f);
            int hits = 0;
            s.Events.Subscribe<PlayerDamaged>(e =>
            {
                hits++;
                Assert.IsTrue(e.From.HasValue && Vec3.Distance(e.From.Value, z.Position) < 0.01f, "the harm says where it came from");
            });
            TestSupport.Run(s, 0.1, 0.1);
            Assert.Greater(z.WindUp, 0f, "the arms go up at once");
            Assert.AreEqual(0, hits, "nothing has landed yet");
            TestSupport.Run(s, 0.3, 0.1);
            Assert.AreEqual(0, hits);
            TestSupport.Run(s, 0.3, 0.1);
            Assert.AreEqual(1, hits, "the blow lands when the wind-up is over");
            Assert.AreEqual(0f, z.WindUp);
        }

        [Test]
        public void SteppingOutOfReach_WhileTheArmsAreUp_AvoidsTheBlow()
        {
            GameSession s = Session(8102);
            ZombieState z = Facing(s, 1.3f);
            int hits = 0;
            s.Events.Subscribe<PlayerDamaged>(e => hits++);
            TestSupport.Run(s, 0.1, 0.1);
            Assert.Greater(z.WindUp, 0f);
            Vec3 p = s.Player.Position;
            s.Player.Position = new Vec3(p.X - 2.2f, p.Y, p.Z);
            TestSupport.Run(s, 0.6, 0.1);
            Assert.AreEqual(0, hits, "it struck where the survivor had stood");

            // Round its side works as well as back.
            s = Session(8102);
            z = Facing(s, 1.3f);
            s.Events.Subscribe<PlayerDamaged>(e => hits++);
            TestSupport.Run(s, 0.1, 0.1);
            s.Player.Position = new Vec3(z.Position.X + 0.5f, z.Position.Y, z.Position.Z + 1.2f);
            TestSupport.Run(s, 0.5, 0.1);
            Assert.AreEqual(0, hits, "it struck ahead of it, not behind");
        }

        [Test]
        public void ColonistsAndStreetWalkers_AreStruckByTheSameAnnouncedBlow()
        {
            GameSession s = Session(8103);
            ColonistState c = s.World.Colonists.Values.First();
            c.Recruited = true;
            c.Position = new Vec3(s.Player.Position.X + 60f, s.Player.Position.Y, s.Player.Position.Z);
            ZombieState z = s.Zombies.Spawn(c.Position + new Vec3(1.2f, 0f, 0f), "wanderer", new DeterministicRandom(1));
            z.Yaw = -90f;
            var hurt = new List<EntityId>();
            s.Zombies.ColonistHit += (id, dmg, from) => hurt.Add(id);
            s.Zombies.Tick(0.1);
            Assert.AreEqual(c.Id, z.WindUpTarget);
            Assert.IsEmpty(hurt);
            for (int i = 0; i < 6; i++) s.Zombies.Tick(0.1);
            CollectionAssert.AreEqual(new[] { c.Id }, hurt);

            s = Session(8104);
            var crowd = new OneWalker { At = new Vec3(s.Player.Position.X + 60f, s.Player.Position.Y, s.Player.Position.Z) };
            s.Zombies.Crowd = crowd;
            z = s.Zombies.Spawn(crowd.At + new Vec3(1.2f, 0f, 0f), "wanderer", new DeterministicRandom(1));
            z.Yaw = -90f;
            s.Zombies.Tick(0.1);
            Assert.AreEqual(7, z.WindUpPrey, "it remembers whom the blow is for");
            Assert.AreEqual(0, crowd.Struck);
            for (int i = 0; i < 6; i++) s.Zombies.Tick(0.1);
            Assert.AreEqual(1, crowd.Struck);
        }

        private sealed class OneWalker : IPreySource
        {
            public Vec3 At;
            public int Struck;

            public bool TryNearest(Vec3 from, float range, out int key, out Vec3 position)
            {
                key = 7;
                return TryLocate(7, out position) && Vec3.Distance(from, position) <= range;
            }

            public bool TryLocate(int key, out Vec3 position)
            {
                position = At;
                return key == 7;
            }

            public void Strike(int key, EntityId by, float damage) => Struck++;
        }

        /// <summary>Infected in a ring round a place, each within reach of it and facing it.</summary>
        private static List<ZombieState> Ring(GameSession s, Vec3 at, int count)
        {
            var ring = new List<ZombieState>();
            for (int i = 0; i < count; i++)
            {
                double turn = i * 2 * System.Math.PI / count;
                ZombieState z = s.Zombies.Spawn(at + new Vec3((float)System.Math.Sin(turn), 0f, (float)System.Math.Cos(turn)) * 1.2f, "wanderer", new DeterministicRandom(1));
                z.Yaw = (float)(turn * 180 / System.Math.PI) + 180f;
                ring.Add(z);
            }
            return ring;
        }

        private static bool StrikesAtSurvivor(ZombieState z) => z.WindUp > 0f && !z.WindUpTarget.IsValid && z.WindUpPrey < 0;

        [TestCase(DifficultyPreset.Survival, ZombieSystem.StrikersAtOnce)]
        [TestCase(DifficultyPreset.Hardcore, ZombieSystem.StrikersAtOnce)]
        [TestCase(DifficultyPreset.Exploration, ZombieSystem.StrikersExploring)]
        public void ACrowdTakesTurns_AndNeverStrikesAllAtOnce(DifficultyPreset preset, int most)
        {
            GameSession s = Session(8160);
            s.World.Settings.Preset = preset;
            List<ZombieState> ring = Ring(s, s.Player.Position, 10);
            ZombieArchetype wanderer = TestSupport.Content.Archetype("wanderer");
            int landed = 0, mostLanded = 0, mostRaised = 0;
            var blows = ring.ToDictionary(z => z.Id, _ => 0);
            using (s.Events.Subscribe<PlayerDamaged>(_ => landed++))
                for (int i = 0; i < 200; i++)
                {
                    s.Player.Vitals.Health = 100f;
                    landed = 0;
                    s.Zombies.Tick(0.1);
                    mostLanded = System.Math.Max(mostLanded, landed);
                    mostRaised = System.Math.Max(mostRaised, ring.Count(StrikesAtSurvivor));
                    foreach (ZombieState z in ring)
                        if (z.WindUp >= wanderer.AttackWindup) blows[z.Id]++;
                        else if (z.AttackCooldown <= 0f) Assert.AreEqual(0f, z.WindUp, "whoever waits has its arms down");
                }
            Assert.AreEqual(most, mostRaised);
            Assert.That(mostLanded, Is.InRange(1, most));
            Assert.GreaterOrEqual(blows.Values.Min() * 2, blows.Values.Max(), "nobody is left waiting while others strike again and again: " + string.Join(", ", blows.Values));
        }

        [Test]
        public void OnlyBlowsAtTheSurvivor_TakeATurn()
        {
            GameSession s = Session(8161);
            var crowd = new OneWalker { At = new Vec3(s.Player.Position.X + 60f, s.Player.Position.Y, s.Player.Position.Z) };
            s.Zombies.Crowd = crowd;
            List<ZombieState> there = Ring(s, crowd.At, 7), here = Ring(s, s.Player.Position, 7);
            // Far ones think less often.
            int raised = 0;
            for (int i = 0; i < 4; i++)
            {
                s.Zombies.Tick(0.1);
                raised = System.Math.Max(raised, there.Count(z => z.WindUp > 0f && z.WindUpPrey == 7));
            }
            Assert.AreEqual(there.Count, raised, "nobody waits for a turn at a walker");
            Assert.AreEqual(ZombieSystem.StrikersAtOnce, here.Count(StrikesAtSurvivor));
            // One that is knocked down gives its turn to the next.
            ZombieState struck = here.First(StrikesAtSurvivor);
            s.Zombies.Push(struck.Id, s.Player.Position, new HitImpact { KnockdownChance = 1f, ByPlayer = true });
            Assert.IsTrue(struck.IsDown);
            s.Zombies.Tick(0.1);
            Assert.AreEqual(ZombieSystem.StrikersAtOnce, here.Count(StrikesAtSurvivor));
        }

        [Test]
        public void WhoseTurnItIs_SurvivesASave()
        {
            GameSession a = Session(8162);
            Ring(a, a.Player.Position, 10);
            void Fight(GameSession s, int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    s.Player.Vitals.Health = 100f;
                    s.Update(0.1);
                }
            }
            Fight(a, 9);
            Assert.IsTrue(a.World.Zombies.Values.Any(StrikesAtSurvivor));
            Assert.IsTrue(a.World.Zombies.Values.Any(z => z.AttackCooldown < 0f), "some are waiting");
            GameSession b = Reload(a);
            Fight(a, 20);
            Fight(b, 20);
            Assert.AreEqual(Payload(a), Payload(b));
        }

        // ------------------------------------------------------------------ staggers and knockdowns

        [Test]
        public void AHardBlow_BreaksOffTheInfectedsOwn_AndThrowsItBack()
        {
            GameSession s = Session(8105);
            ZombieState z = Facing(s, 1.3f);
            int hits = 0;
            s.Events.Subscribe<PlayerDamaged>(e => hits++);
            InfectedStruck struck = null;
            s.Events.Subscribe<InfectedStruck>(e => struck = e);
            TestSupport.Run(s, 0.2, 0.1);
            Assert.Greater(z.WindUp, 0f);
            float x = z.Position.X;
            Assert.IsFalse(s.Zombies.Damage(z.Id, 10f, s.Player.Position, new HitImpact { Kind = HitKind.Blunt, Force = 0.6f }));
            Assert.AreEqual(0f, z.WindUp, "the blow is broken off");
            Assert.Greater(z.Stagger, ZombieSystem.StaggerMin - 0.01f);
            Assert.IsNotNull(struck);
            Assert.IsTrue(struck.Staggered);
            Assert.IsFalse(struck.Killed);
            TestSupport.Run(s, 0.3, 0.1);
            Assert.AreEqual(0, hits);
            Assert.AreEqual(0.6f, z.Position.X - x, 0.05f, "thrown away from the survivor");
        }

        [Test]
        public void ALightBlow_DoesNotStagger_AndPlainHarmMovesNobody()
        {
            GameSession s = Session(8106);
            ZombieState z = Facing(s, 1.3f);
            TestSupport.Run(s, 0.2, 0.1);
            float windUp = z.WindUp;
            s.Zombies.Damage(z.Id, 5f, s.Player.Position, new HitImpact { Kind = HitKind.Fist, Force = 0.2f });
            Assert.AreEqual(0f, z.Stagger);
            Assert.AreEqual(windUp, z.WindUp);
            z.PushX = z.PushZ = 0f;
            int struck = 0;
            s.Events.Subscribe<InfectedStruck>(e => struck++);
            s.Zombies.Damage(z.Id, 5f, s.Player.Position);
            Assert.AreEqual(0f, z.PushX);
            Assert.AreEqual(0, struck, "harm that is no blow (fire, wire) announces none");
        }

        [Test]
        public void TwoStaggersRunning_SteadyIt_SoNothingIsHitHelplessForever()
        {
            GameSession s = Session(8107);
            ZombieState z = Facing(s, 1.2f);
            var hard = new HitImpact { Kind = HitKind.Blunt, Force = 0.5f };
            int hits = 0;
            s.Events.Subscribe<PlayerDamaged>(e => hits++);
            z.Health = 10000f;
            for (int i = 0; i < 60; i++)
            {
                // A hard blow every third of a second, for as long as it takes.
                if (i % 3 == 0) s.Zombies.Damage(z.Id, 1f, s.Player.Position, hard);
                z.Position = new Vec3(s.Player.Position.X + 1.2f, s.Player.Position.Y, s.Player.Position.Z);
                TestSupport.Run(s, 0.1, 0.1);
            }
            Assert.Greater(hits, 0, "it gets its own blow in");
        }

        [Test]
        public void KnockedDown_ItLies_GetsUp_AndOnlyThenFightsAgain()
        {
            GameSession s = Session(8108);
            ZombieState z = Facing(s, 1.3f);
            int hits = 0;
            s.Events.Subscribe<PlayerDamaged>(e => hits++);
            InfectedStruck struck = null;
            s.Events.Subscribe<InfectedStruck>(e => struck = e);
            s.Zombies.Damage(z.Id, 5f, s.Player.Position, new HitImpact { Kind = HitKind.Blunt, Force = 0.1f, KnockdownChance = 1f });
            Assert.IsTrue(z.IsDown);
            Assert.IsTrue(struck.Down);
            Vec3 where = z.Position;
            TestSupport.Run(s, ZombieSystem.DownSeconds, 0.1);
            Assert.IsTrue(z.IsDown, "still getting up");
            Assert.Less(Vec3.Distance(where, z.Position), 0.2f, "it goes nowhere");
            Assert.AreEqual(0, hits);
            TestSupport.Run(s, ZombieSystem.GetUpSeconds + 0.2, 0.1);
            Assert.IsFalse(z.IsDown);
            s.Zombies.Damage(z.Id, 5f, s.Player.Position, new HitImpact { Kind = HitKind.Blunt, Force = 1f, KnockdownChance = 1f });
            Assert.IsFalse(z.IsDown, "not knocked straight back down");
            Assert.AreEqual(0f, z.Stagger);
            TestSupport.Run(s, 2, 0.1);
            Assert.Greater(hits, 0, "and it fights on");
        }

        [Test]
        public void ARunner_IsStaggeredByLess()
        {
            GameSession s = Session(8109);
            ZombieState wanderer = Facing(s, 1.3f), runner = Facing(s, 1.3f, "runner");
            var blow = new HitImpact { Kind = HitKind.Blunt, Force = 0.3f };
            s.Zombies.Damage(wanderer.Id, 1f, s.Player.Position, blow);
            s.Zombies.Damage(runner.Id, 1f, s.Player.Position, blow);
            Assert.AreEqual(0f, wanderer.Stagger);
            Assert.Greater(runner.Stagger, 0f);
        }

        // ------------------------------------------------------------------ weapon classes

        private static void Hold(GameSession s, string item)
        {
            s.Player.Inventory.ClearAll();
            Assert.IsTrue(s.Player.Inventory.TryAdd(item, 1), item);
            s.SelectHotbar(0);
            Assert.AreEqual(item, s.EquippedItem?.Id);
        }

        /// <summary>One swing at everybody given, with the arms rested; returns the harm each took.</summary>
        private static List<float> Swing(GameSession s, bool charged, params ZombieState[] at)
        {
            s.Player.NextActionTime = 0;
            s.Player.Vitals.Stamina = 100f;
            foreach (ZombieState z in at)
            {
                z.Health = 10000f;
                z.Down = z.Stagger = z.StaggerClock = 0f;
                z.Staggers = 0;
            }
            OpResult r = s.MeleeAttack(at.Select(z => z.Id).ToArray(), charged);
            Assert.IsTrue(r.Ok, r.Message);
            return at.Select(z => 10000f - z.Health).ToList();
        }

        [Test]
        public void EachWeaponClass_ReachesAsManyAsItShould_NearestFirst()
        {
            GameSession s = Session(8120);
            ZombieState far = Facing(s, 1.6f), near = Facing(s, 0.9f), middle = Facing(s, 1.2f);
            void Reaches(string weapon, int count)
            {
                Hold(s, weapon);
                List<float> harm = Swing(s, false, far, near, middle);
                Assert.Greater(harm[1], 0f, weapon + " hits the nearest");
                Assert.AreEqual(count, harm.Count(h => h > 0f), weapon);
                if (count == 2) Assert.AreEqual(0f, harm[0], weapon + " leaves the furthest");
            }

            Reaches("kitchen_knife", 1);
            Reaches("spear_crafted", 1);
            Reaches("machete", 2);
            Reaches("katana", 3);
            Reaches("metal_axe", 1);
            Reaches("lead_pipe", 1);
            Reaches("baseball_bat", 2);
            Reaches("sledgehammer", 3);
            s.Player.Inventory.ClearAll();
            Assert.AreEqual(1, Swing(s, false, far, near, middle).Count(h => h > 0f), "a fist hits one");
        }

        [Test]
        public void ASwing_LosesForceWithEveryBodyItPassesThrough()
        {
            GameSession s = Session(8121);
            ZombieState near = Facing(s, 0.9f), middle = Facing(s, 1.2f), far = Facing(s, 1.6f);
            Hold(s, "sledgehammer");
            float damage = s.EquippedItem.Tool.Damage;
            // Critical blows double some of them; the least of many swings is a plain one.
            var least = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
            for (int i = 0; i < 20; i++)
            {
                List<float> harm = Swing(s, false, near, middle, far);
                for (int k = 0; k < 3; k++) least[k] = System.Math.Min(least[k], harm[k]);
            }
            Assert.AreEqual(damage, least[0], 0.01f);
            Assert.AreEqual(damage * 0.6f, least[1], 0.01f);
            Assert.AreEqual(damage * 0.4f, least[2], 0.01f);
        }

        [Test]
        public void ASledgehammer_FellsThem_AKnifeDoesNot_ButCutsDeepNowAndThen()
        {
            GameSession s = Session(8122);
            ZombieState z = Facing(s, 1f);
            Hold(s, "sledgehammer");
            int down = 0, staggered = 0;
            for (int i = 0; i < 60; i++)
            {
                Swing(s, false, z);
                if (z.IsDown) down++;
                else if (z.Stagger > 0f) staggered++;
            }
            Assert.That(down, Is.InRange(15, 42), "about half of its blows");
            Assert.AreEqual(60, down + staggered, "the rest make it reel");

            Hold(s, "hunting_knife");
            float damage = s.EquippedItem.Tool.Damage;
            int deep = 0;
            for (int i = 0; i < 100; i++)
            {
                float harm = Swing(s, false, z)[0];
                Assert.IsFalse(z.IsDown);
                Assert.IsTrue(System.Math.Abs(harm - damage) < 0.02f || System.Math.Abs(harm - damage * 3f) < 0.02f, $"{harm}: a swing in reach never misses");
                if (harm > damage * 2f) deep++;
            }
            Assert.That(deep, Is.InRange(3, 30), "a critical stab does three times the harm");
        }

        [Test]
        public void AChargedBlow_HitsHarder_CostsMore_AndIsOnlyForBigWeapons()
        {
            GameSession s = Session(8123);
            ZombieState z = Facing(s, 1f);
            float Least(bool charged)
            {
                float least = float.MaxValue;
                for (int i = 0; i < 12; i++) least = System.Math.Min(least, Swing(s, charged, z)[0]);
                return least;
            }

            Hold(s, "sledgehammer");
            Assert.AreEqual(Least(false) * MeleeRules.ChargeDamage, Least(true), 0.05f);
            Swing(s, false, z);
            float plain = 100f - s.Player.Vitals.Stamina;
            Swing(s, true, z);
            Assert.AreEqual(plain * MeleeRules.ChargeStamina, 100f - s.Player.Vitals.Stamina, 0.05f);

            Hold(s, "kitchen_knife");
            Assert.AreEqual(Least(false), Least(true), 0.01f, "a knife is not drawn back");
        }

        [Test]
        public void OutOfBreath_BlowsAreWeakerAndSlower_AndThenRefused()
        {
            GameSession s = Session(8124);
            ZombieState z = Facing(s, 1f);
            Hold(s, "lead_pipe");
            z.Health = 10000f;
            s.Player.Vitals.Stamina = 100f;
            Assert.IsFalse(s.Winded);
            s.MeleeAttack(new[] { z.Id });
            double rested = s.Player.NextActionTime - s.Now;
            s.Player.NextActionTime = 0;
            s.Player.Vitals.Stamina = 20f;
            Assert.IsTrue(s.Winded);
            Assert.IsTrue(s.MeleeAttack(new[] { z.Id }).Ok);
            Assert.AreEqual(rested * MeleeRules.TiredCooldown, s.Player.NextActionTime - s.Now, 0.001);
            s.Player.NextActionTime = 0;
            s.Player.Vitals.Stamina = 1f;
            Assert.IsFalse(s.CanSwing(out string why));
            Assert.AreEqual("Too exhausted to swing.", why);
            Assert.AreEqual("exhausted", s.MeleeAttack(new[] { z.Id }).Code);
        }

        [Test]
        public void ABodyOnTheGround_TakesTwiceTheHarm()
        {
            GameSession s = Session(8125);
            ZombieState z = Facing(s, 1f);
            Hold(s, "metal_axe");
            float damage = s.EquippedItem.Tool.Damage, least = float.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                z.Health = 10000f;
                z.Down = 2f;
                s.Player.NextActionTime = 0;
                s.Player.Vitals.Stamina = 100f;
                s.MeleeAttack(new[] { z.Id });
                least = System.Math.Min(least, 10000f - z.Health);
            }
            Assert.AreEqual(damage * MeleeRules.DownedDamage, least, 0.01f);
        }

        [Test]
        public void WeaponsAreWorthTheirWeight()
        {
            float Damage(string id) => TestSupport.Content.Items.Get(id).Tool.Damage;
            Assert.AreEqual(34f, Damage("sledgehammer"), 0.5f);
            Assert.AreEqual(30f, Damage("katana"), 0.5f);
            Assert.AreEqual(24f, Damage("axe"), 0.5f);
            Assert.AreEqual(24f, Damage("machete"), 0.5f);
            Assert.AreEqual(18f, Damage("baseball_bat"), 0.5f);
            Assert.AreEqual(17f, Damage("lead_pipe"), 0.5f);
            Assert.AreEqual(16f, Damage("crowbar"), 0.5f);
            Assert.AreEqual(11f, Damage("kitchen_knife"), 0.5f);
        }

        [Test]
        public void EveryWeapon_TrainsBladesOrBlunt()
        {
            string Skill(string id) => MeleeRules.SkillOf(TestSupport.Content.Items.Get(id).Tool);
            foreach (string blade in new[] { "kitchen_knife", "machete", "katana", "metal_axe", "spear_crafted" }) Assert.AreEqual(SkillIds.Blades, Skill(blade), blade);
            foreach (string blunt in new[] { "lead_pipe", "hammer", "baseball_bat", "sledgehammer", "crowbar" }) Assert.AreEqual(SkillIds.Blunt, Skill(blunt), blunt);
            Assert.AreEqual(SkillIds.Blunt, MeleeRules.SkillOf(null), "and so do fists");
        }

        // ------------------------------------------------------------------ shoving

        private static OpResult ShoveAt(GameSession s, params ZombieState[] at)
        {
            s.Player.NextActionTime = 0;
            return s.Shove(at.Select(z => z.Id).ToArray());
        }

        [Test]
        public void AShove_HurtsNobody_ButThrowsThreeBackAndBreaksOffABlow()
        {
            GameSession s = Session(8140);
            ZombieState[] four = { Facing(s, 0.8f), Facing(s, 1.0f), Facing(s, 1.2f), Facing(s, 1.4f) };
            four[0].WindUp = 0.3f;
            float health = four[0].Health;
            var struck = new List<InfectedStruck>();
            s.Events.Subscribe<InfectedStruck>(struck.Add);
            s.Player.Vitals.Stamina = 100f;
            Assert.IsTrue(ShoveAt(s, four).Ok);
            Assert.AreEqual(3, struck.Count, "the fourth is out of the way");
            Assert.IsTrue(struck.All(e => e.Kind == HitKind.Shove && e.Amount == 0f && !e.Killed));
            Assert.AreEqual(health, four[0].Health);
            Assert.AreEqual(0f, four[0].WindUp, "its blow is broken off");
            for (int i = 0; i < 3; i++) Assert.IsTrue(four[i].IsDown || four[i].Stagger >= 0.79f, "each reels or falls");
            Assert.IsFalse(four[3].IsDown || four[3].Stagger > 0f);
            Assert.AreEqual(93f, s.Player.Vitals.Stamina, 0.01f);
            Assert.AreEqual("busy", s.Shove(new[] { four[0].Id }).Code);

            float x = four[2].Position.X;
            TestSupport.Run(s, 0.6, 0.1);
            Assert.Greater(four[2].Position.X, x + 0.9f, "thrown back");
        }

        [Test]
        public void AShoveFromBehind_FellsMore_AndOneOutOfBreathFellsFewer()
        {
            GameSession s = Session(8141);
            int Felled(float yaw, float stamina, string who)
            {
                int down = 0;
                for (int i = 0; i < 80; i++)
                {
                    ZombieState z = Facing(s, 1f, who);
                    z.Yaw = yaw;
                    s.Player.Vitals.Stamina = stamina;
                    ShoveAt(s, z);
                    if (z.IsDown) down++;
                    s.World.Zombies.Remove(z.Id);
                }
                return down;
            }

            int front = Felled(-90f, 100f, "wanderer"), back = Felled(90f, 100f, "wanderer"), tired = Felled(-90f, 20f, "wanderer"), runner = Felled(-90f, 100f, "runner");
            Assert.That(front, Is.InRange(10, 32), "about a quarter");
            Assert.Greater(back, front + 8, "half of them from behind");
            Assert.Less(tired, front, "half as many when out of breath");
            Assert.Greater(runner, front, "the quick ones are light on their feet");
        }

        [Test]
        public void AShove_SaysWhyItCannot()
        {
            GameSession s = Session(8142);
            ZombieState z = Facing(s, 1f);
            s.Player.Vitals.Stamina = 2f;
            OpResult r = ShoveAt(s, z);
            Assert.AreEqual("exhausted", r.Code);
            Assert.AreEqual("Too tired to shove.", r.Message);
            z.Down = 2f;
            r = s.Stomp(z.Id);
            Assert.AreEqual("Too tired to stomp.", r.Message);
            s.Player.Vitals.Stamina = 100f;
            Assert.IsTrue(ShoveAt(s).Ok, "shoving the air is allowed");
        }

        [Test]
        public void ABoot_FinishesOneThatIsDown_AndOnlyThen()
        {
            GameSession s = Session(8143);
            ZombieState z = Facing(s, 1f);
            Assert.AreEqual("standing", s.Stomp(z.Id).Code);
            Assert.AreEqual(100f, s.Player.Vitals.Stamina, 0.01f, "a refusal costs nothing");
            int stomps = 0;
            z.Down = ZombieSystem.DownSeconds + ZombieSystem.GetUpSeconds;
            while (!z.IsDead && stomps < 6)
            {
                OpResult r = s.Stomp(z.Id);
                Assert.IsTrue(r.Ok, r.Message);
                stomps++;
                TestSupport.Run(s, ShoveRules.StompCooldown + 0.05, 0.1);
            }
            Assert.IsTrue(z.IsDead, "a knocked-down wanderer can be finished before it is up");
            Assert.That(stomps, Is.InRange(2, 3));
            Assert.AreEqual("missing", s.Stomp(z.Id).Code);
        }

        // ------------------------------------------------------------------ sneaking up

        private static void Crouch(GameSession s, bool crouching = true, bool moving = false)
        {
            s.Player.Activity = new PlayerActivity { Crouching = crouching, Moving = moving };
        }

        /// <summary>An unaware infected <paramref name="distance"/> metres east with its back to the survivor, that stays where it is.</summary>
        private static ZombieState Turned(GameSession s, float distance)
        {
            ZombieState z = Facing(s, distance);
            z.Yaw = 90f;
            z.IdleTimer = 100f;
            return z;
        }

        [Test]
        public void ACrouchedSurvivor_IsSensedLater_LeastOfAllFromBehind()
        {
            ZombieArchetype a = ZombieArchetype.Wanderer();
            var z = new ZombieState { Position = new Vec3(0f, 0f, 0f), Yaw = 0f };
            Vec3 ahead = new Vec3(0f, 0f, 2f), behind = new Vec3(0f, 0f, -2f), side = new Vec3(2f, 0f, 0f);
            Assert.AreEqual(2.5f, StealthRules.SenseRadius(z, a, behind, false, false), 0.001f, "on foot nothing changes");
            Assert.AreEqual(3.25f, StealthRules.SenseRadius(z, a, behind, false, true), 0.001f);
            Assert.AreEqual(1.125f, StealthRules.SenseRadius(z, a, ahead, true, false), 0.001f);
            Assert.AreEqual(1.125f, StealthRules.SenseRadius(z, a, side, true, false), 0.001f, "beside it is not behind it");
            Assert.AreEqual(0.675f, StealthRules.SenseRadius(z, a, behind, true, false), 0.001f);

            GameSession s = Session(8150);
            ZombieState back = Turned(s, 1.2f);
            Crouch(s);
            TestSupport.Run(s, 3.0, 0.1);
            Assert.IsTrue(StealthRules.Unaware(back), "a crouched survivor can stand right behind it");
            Crouch(s, false);
            TestSupport.Run(s, 0.3, 0.1);
            Assert.IsFalse(StealthRules.Unaware(back), "one who stands up there cannot");
        }

        [Test]
        public void HalfMadeOut_IsKeptInASave()
        {
            GameSession a = Session(8155);
            ZombieState z = Facing(a, 8f);
            z.IdleTimer = 100f;
            Crouch(a);
            TestSupport.Run(a, 0.3, 0.1);
            Assert.That(z.Awareness, Is.InRange(0.1f, 0.9f));
            GameSession b = Reload(a);
            Crouch(b);
            Assert.AreEqual(z.Awareness, b.World.Zombies[z.Id].Awareness);
            TestSupport.Run(a, 1.0, 0.1);
            TestSupport.Run(b, 1.0, 0.1);
            Assert.AreEqual(ZombieMode.Chase, z.Mode);
            Assert.AreEqual(Payload(a), Payload(b));
        }

        [Test]
        public void SomebodyCrouchedInTheOpen_IsMadeOutInAMoment_AndForgottenAgain()
        {
            GameSession s = Session(8151);
            ZombieState z = Facing(s, 8f);
            z.IdleTimer = 100f;
            Crouch(s);
            TestSupport.Run(s, 0.4, 0.1);
            Assert.That(z.Awareness, Is.InRange(0.3f, 0.9f), "it has begun to notice");
            Assert.AreEqual(ZombieMode.Idle, z.Mode);
            Vec3 p = s.Player.Position;
            s.Player.Position = new Vec3(p.X - 60f, p.Y, p.Z);
            TestSupport.Run(s, 3.0, 0.1);
            Assert.AreEqual(0f, z.Awareness, "and forgets who is gone");
            Assert.AreEqual(ZombieMode.Idle, z.Mode);
            s.Player.Position = p;
            TestSupport.Run(s, 1.2, 0.1);
            Assert.AreEqual(ZombieMode.Chase, z.Mode);
            ZombieState next = Facing(s, 9f);
            Crouch(s, false);
            TestSupport.Run(s, 0.1, 0.1);
            Assert.AreEqual(ZombieMode.Chase, next.Mode, "somebody on their feet is noticed at once");
            Assert.Less(StealthRules.SecondsToNotice(ZombieArchetype.Wanderer(), 4f), StealthRules.SecondsToNotice(ZombieArchetype.Wanderer(), 12f), "the further off, the longer it looks");
        }

        [Test]
        public void ABladeFromBehind_KillsWithoutASound()
        {
            GameSession s = Session(8152);
            ZombieState z = Turned(s, 1f), other = Turned(s, 9f);
            Hold(s, "hunting_knife");
            int durability = s.Player.EquippedStack.Durability, wear = s.EquippedItem.Tool.WearPerUse;
            Crouch(s);
            Assert.IsTrue(s.CanTakeDown(z.Id, out string why), why);
            Assert.IsTrue(s.Seize(z.Id, 0.6f).Ok);
            TestSupport.Run(s, 0.5, 0.1);
            Assert.IsTrue(StealthRules.Unaware(z), "held, not alarmed");
            OpResult r = s.TakeDown(z.Id);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsTrue(z.IsDead);
            Assert.AreEqual(94f, s.Player.Vitals.Stamina, 0.6f);
            Assert.AreEqual(durability - wear * 2, s.Player.EquippedStack.Durability, "hard on the blade");
            TestSupport.Run(s, 1.0, 0.1);
            Assert.AreEqual(ZombieMode.Idle, other.Mode, "the next one heard nothing");
        }

        [Test]
        public void BareHandsFromBehind_PutItOnTheGround()
        {
            GameSession s = Session(8153);
            ZombieState z = Turned(s, 1f);
            s.Player.Inventory.ClearAll();
            Crouch(s);
            float health = z.Health;
            Assert.IsTrue(s.TakeDown(z.Id).Ok);
            Assert.IsTrue(z.IsDown);
            Assert.AreEqual(health - MeleeRules.FistDamage * StealthRules.TakedownDamage, z.Health, 0.01f);
        }

        [Test]
        public void ATakedown_SaysWhatIsMissing()
        {
            GameSession s = Session(8154);
            string Why(ZombieState z)
            {
                s.CanTakeDown(z.Id, out string why);
                OpResult r = s.TakeDown(z.Id);
                Assert.AreEqual("cannot_take_down", r.Code);
                Assert.AreEqual(why, r.Message);
                Assert.AreEqual(100f, s.Player.Vitals.Stamina, "a refusal costs nothing");
                return why;
            }

            ZombieState a = Turned(s, 1f);
            Crouch(s, false);
            Assert.AreEqual("Crouch to come up on it unheard.", Why(a));
            Crouch(s);
            Assert.AreEqual("Get closer.", Why(Turned(s, 2f)));
            Assert.AreEqual("Get behind it.", Why(Facing(s, 1f)));
            a.Mode = ZombieMode.Chase;
            Assert.AreEqual("It is hunting.", Why(a), "somebody else: it knows nothing of the survivor");
            a.Awareness = 1f;
            Assert.AreEqual("It has noticed you.", Why(a));
            a.Mode = ZombieMode.Idle;
            a.Awareness = 0f;
            a.Health = 0f;
            a.Mode = ZombieMode.Dead;
            Assert.AreEqual("Nothing there.", Why(a));
            ZombieState b = Turned(s, 1f);
            s.Player.Vitals.Stamina = 1f;
            s.CanTakeDown(b.Id, out string tired);
            Assert.AreEqual("Too tired.", tired);
        }

        [Test]
        public void OneThatHuntsAWalker_KnowsNothingOfTheSurvivor_UntilTheyStrikeIt()
        {
            foreach (bool shove in new[] { false, true })
            {
                GameSession s = Session(8156);
                var crowd = new OneWalker { At = new Vec3(s.Player.Position.X + 12f, s.Player.Position.Y, s.Player.Position.Z) };
                s.Zombies.Crowd = crowd;
                // It has its back to the survivor.
                ZombieState z = Facing(s, 4f);
                z.Yaw = 90f;
                TestSupport.Run(s, 0.6, 0.1);
                Assert.AreEqual(ZombieMode.Chase, z.Mode);
                Assert.IsTrue(StealthRules.HuntsAnother(z));
                Assert.IsFalse(StealthRules.Unaware(z), "and is no easier to take from behind for it");
                // Something that is not the survivor's hand tells it nothing of them.
                s.Zombies.Damage(z.Id, 1f, z.Position + new Vec3(3f, 0f, 0f), new HitImpact { Kind = HitKind.Blunt });
                Assert.IsTrue(StealthRules.HuntsAnother(z));
                var blow = new HitImpact { Kind = HitKind.Blunt, ByPlayer = true };
                if (shove) s.Zombies.Push(z.Id, s.Player.Position, blow);
                else s.Zombies.Damage(z.Id, 1f, s.Player.Position, blow);
                Assert.AreEqual(1f, z.Awareness);
                Assert.AreEqual(0f, z.ModeTime, "its hunt for the survivor begins now");
                Assert.IsFalse(StealthRules.HuntsAnother(z));
            }
        }

        // ------------------------------------------------------------------ guns

        [Test]
        public void TheReadout_CountsLooseRoundsAndThoseInSpareMagazines()
        {
            GameSession s = Session(8130);
            Assert.AreEqual(0, s.CarriedRounds, "no gun, nothing to count");
            ItemDefinition gun = TestSupport.Content.Items.All.First(d => FirearmRules.UsesMagazine(d));
            Inventory pack = s.Player.Inventory;
            pack.ClearAll();
            Assert.IsTrue(pack.TryAdd(gun.Id, 1));
            Assert.IsTrue(pack.TryAdd(gun.Firearm.Ammo, 5));
            Assert.IsTrue(pack.TryAdd(gun.Firearm.Magazine, 1, -1, new ItemState(rounds: 4)));
            s.SelectHotbar(0);
            Assert.AreEqual(gun.Id, s.HeldFirearm?.Id);
            Assert.AreEqual(9, s.CarriedRounds);
            Assert.IsTrue(s.Reload().Ok, "the magazine goes in");
            Assert.AreEqual(4, FirearmRules.Rounds(s.Player.EquippedStack));
            Assert.AreEqual(5, s.CarriedRounds, "what is in the gun is not carried twice");
        }

        /// <summary>A loaded firearm in the hands, in working order.</summary>
        private static void HoldGun(GameSession s, string id, int rounds = 5)
        {
            Inventory pack = s.Player.Inventory;
            pack.ClearAll();
            ItemDefinition gun = TestSupport.Content.Items.Get(id);
            var state = FirearmRules.UsesMagazine(gun) ? new ItemState(rounds: rounds, magazine: gun.Firearm.Magazine) : new ItemState(rounds: rounds);
            Assert.IsTrue(pack.TryAdd(id, 1, -1, state));
            s.SelectHotbar(0);
            Assert.IsTrue(s.HeldFirearmLoaded, id);
        }

        /// <summary>Every projectile lands on <paramref name="z"/>, <paramref name="zone"/>.</summary>
        private static ShotTrace All(ZombieState z, HitZone zone) => (pellets, hits) =>
        {
            foreach (ShotOffset _ in pellets) hits.Add(new ShotHit(z.Id, zone));
        };

        /// <summary>Fires until a shot goes off (a jam is cleared).</summary>
        private static OpResult ShootNow(GameSession s, bool aiming, ShotTrace trace)
        {
            for (int i = 0; i < 20; i++)
            {
                s.Player.NextActionTime = 0;
                OpResult r = s.Shoot(aiming, trace);
                if (r.Code != "jammed") return r;
                s.Player.NextActionTime = 0;
                s.Reload();
            }
            Assert.Fail("it only jams");
            return default;
        }

        [Test]
        public void AShotHurts_ByWhereItLands()
        {
            GameSession s = Session(8131);
            var landed = new List<ShotLanded>();
            s.Events.Subscribe<ShotLanded>(e => landed.Add(e));
            HoldGun(s, "pistol", 10);
            float damage = s.HeldShotStats.Damage;
            foreach (HitZone zone in new[] { HitZone.Torso, HitZone.Head, HitZone.Legs })
            {
                ZombieState z = Facing(s, 6f);
                z.Health = 10000f;
                Assert.IsTrue(ShootNow(s, true, All(z, zone)).Ok);
                Assert.AreEqual(damage * GunRules.ZoneDamage(zone), 10000f - z.Health, 0.01f, zone.ToString());
                if (zone == HitZone.Legs) Assert.IsTrue(z.Stagger > 0f || z.IsDown, "a leg shot trips");
                s.World.Zombies.Remove(z.Id);
            }
            CollectionAssert.AreEqual(new[] { HitZone.Torso, HitZone.Head, HitZone.Legs }, landed.Select(e => e.Zone).ToList());
            ZombieState walker = Facing(s, 6f);
            OpResult r = ShootNow(s, true, All(walker, HitZone.Head));
            Assert.IsTrue(walker.IsDead, "one in the head is enough");
            StringAssert.StartsWith("Killed!", r.Message);
        }

        [Test]
        public void ACharge_IsOneBlowPerBody_HoweverManyPellets()
        {
            GameSession s = Session(8132);
            HoldGun(s, "shotgun", 6);
            ZombieState a = Facing(s, 4f), b = Facing(s, 5f);
            a.Health = b.Health = 10000f;
            int struck = 0, pellets = 0;
            s.Events.Subscribe<InfectedStruck>(e => struck++);
            s.Events.Subscribe<ShotLanded>(e => pellets += e.Pellets);
            ShotStats stats = s.HeldShotStats;
            Assert.GreaterOrEqual(stats.Pellets, 6);
            Assert.IsTrue(ShootNow(s, true, (offsets, hits) =>
            {
                Assert.AreEqual(stats.Pellets, offsets.Count);
                for (int i = 0; i < offsets.Count; i++) hits.Add(new ShotHit(i % 4 == 0 ? b.Id : a.Id, HitZone.Torso));
                hits.Add(new ShotHit(b.Id, HitZone.Head)); // one more than there were
            }).Ok);
            Assert.AreEqual(2, struck, "each body feels the charge once");
            Assert.AreEqual(stats.Pellets, pellets, "never more hits than pellets");
            Assert.AreEqual(stats.Damage * stats.Pellets, 20000f - a.Health - b.Health, 0.05f);
        }

        [Test]
        public void ShotsStray_LessWhenAimedStillAndCrouched_AndMoreAfterEachOther()
        {
            GameSession s = Session(8133);
            HoldGun(s, "assault_rifle", 30);
            Assert.IsTrue(s.HeldShotStats.Automatic);
            float aimed = s.GunSpread(true), hip = s.GunSpread(false);
            Assert.AreEqual(GunRules.FromHip, hip / aimed, 0.01f);
            Crouch(s);
            Assert.Less(s.GunSpread(true), aimed);
            Crouch(s, false, true);
            float walking = s.GunSpread(true);
            Assert.Greater(walking, aimed);
            s.Player.Activity = new PlayerActivity { Moving = true, Sprinting = true };
            Assert.Greater(s.GunSpread(true), walking);
            Crouch(s, false);

            Assert.IsTrue(ShootNow(s, true, null).Ok);
            Assert.AreEqual(aimed + GunRules.BloomPerShot, s.GunSpread(true), 0.01f);
            Assert.IsTrue(ShootNow(s, true, null).Ok);
            Assert.AreEqual(aimed + 2f * GunRules.BloomPerShot, s.GunSpread(true), 0.05f);
            TestSupport.Run(s, 1.0, 0.1);
            Assert.AreEqual(aimed, s.GunSpread(true), 0.001f, "the aim settles");

            WoundRules.Inflict(s.Player.Vitals, WoundKind.Fracture, "left forearm");
            Assert.Greater(s.GunSpread(true), aimed * 1.2f, "a broken arm shakes");
            Assert.AreEqual(aimed * WoundRules.ArmFactor(s.Player.Vitals, 1.4f), s.GunSpread(true), aimed * 0.1f, "and counts once");
            ConditionState c = s.Player.EnsureCondition();
            c.Fatigue = c.Panic = 100f;
            Assert.LessOrEqual(s.GunSpread(true), aimed * 2.4f + 0.001f, "nothing the body does to the aim goes past its limit");
        }

        [Test]
        public void EveryProjectile_LeavesInsideTheSpread()
        {
            GameSession s = Session(8134);
            foreach (string id in new[] { "pistol", "shotgun", "hunting_rifle" })
            {
                HoldGun(s, id, 4);
                float widest = 0f;
                for (int i = 0; i < 30; i++)
                {
                    s.World.Clock.Advance(3.0); // the aim has settled
                    s.Player.Inventory.SetSlotRaw(0, s.Player.EquippedStack.WithState(s.Player.EquippedStack.State.WithRounds(4)));
                    float allowed = s.GunSpread(false);
                    Assert.IsTrue(ShootNow(s, false, (offsets, hits) =>
                    {
                        foreach (ShotOffset o in offsets) widest = System.Math.Max(widest, (float)System.Math.Sqrt(o.Right * o.Right + o.Up * o.Up) / allowed);
                    }).Ok);
                }
                Assert.That(widest, Is.InRange(0.4f, 1.0001f), id);
            }
        }

        [Test]
        public void AnEmptyGunClicks_AndCostsNothing()
        {
            GameSession s = Session(8135);
            HoldGun(s, "revolver", 1);
            Assert.IsTrue(ShootNow(s, true, null).Ok);
            Assert.AreEqual("busy", s.Shoot(true, null).Code);
            s.Player.NextActionTime = 0;
            int traced = 0;
            OpResult r = s.Shoot(true, (offsets, hits) => traced++);
            Assert.AreEqual("empty", r.Code);
            StringAssert.Contains("empty", r.Message);
            StringAssert.Contains("[R]", r.Message, "The key is written so that it follows the device and a rebound key.");
            Assert.AreEqual(0, traced);
            s.Player.Inventory.ClearAll();
            s.Player.NextActionTime = 0;
            Assert.AreEqual("cannot_fire", s.Shoot(true, null).Code);
        }

        [Test]
        public void AJammedGun_SaysWhichKeyClearsIt()
        {
            GameSession s = Session(8136);
            HoldGun(s, "pistol", 5);
            int slot = s.Player.SelectedHotbar;
            ItemStack gun = s.Player.Inventory.GetSlot(slot);
            s.Player.Inventory.SetSlotRaw(slot, gun.WithState(gun.State.WithJammed(true)));
            OpResult r = s.Shoot(true, null);
            Assert.AreEqual("jammed", r.Code, r.Message);
            StringAssert.Contains("[R]", r.Message);
        }

        [Test]
        public void ASaveInTheMiddleOfAFirefight_ShootsOnTheSame()
        {
            GameSession a = Session(8136);
            HoldGun(a, "assault_rifle", 30);
            ZombieState z = Facing(a, 9f);
            z.Health = 10000f;
            for (int i = 0; i < 3; i++) Assert.IsTrue(ShootNow(a, false, All(z, HitZone.Torso)).Ok);
            GameSession b = Reload(a);
            Assert.AreEqual(a.GunSpread(false), b.GunSpread(false));
            var first = new List<ShotOffset>();
            var second = new List<ShotOffset>();
            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(ShootNow(a, false, (offsets, hits) => { first.AddRange(offsets); hits.Add(new ShotHit(z.Id, HitZone.Legs)); }).Ok);
                Assert.IsTrue(ShootNow(b, false, (offsets, hits) => { second.AddRange(offsets); hits.Add(new ShotHit(z.Id, HitZone.Legs)); }).Ok);
                TestSupport.Run(a, 0.5, 0.1);
                TestSupport.Run(b, 0.5, 0.1);
            }
            CollectionAssert.AreEqual(first.Select(o => o.Right).ToList(), second.Select(o => o.Right).ToList());
            Assert.AreEqual(Payload(a), Payload(b));
        }

        // ------------------------------------------------------------------ saves

        [Test]
        public void AFight_IsSavedMidBlow_AndPlaysOnIdentically()
        {
            GameSession a = Session(8110);
            ZombieState striking = Facing(a, 1.3f), reeling = Facing(a, 3f), lying = Facing(a, 4f);
            TestSupport.Run(a, 0.2, 0.1);
            a.Zombies.Damage(reeling.Id, 5f, a.Player.Position, new HitImpact { Kind = HitKind.Blunt, Force = 0.9f });
            a.Zombies.Damage(lying.Id, 5f, a.Player.Position, new HitImpact { Kind = HitKind.Blunt, Force = 0.9f, KnockdownChance = 1f });
            Assert.Greater(striking.WindUp, 0f);
            Assert.Greater(reeling.Stagger, 0f);
            Assert.IsTrue(lying.IsDown);

            GameSession b = Reload(a);
            ZombieState loaded = b.World.Zombies[striking.Id];
            Assert.AreEqual(striking.WindUp, loaded.WindUp);
            Assert.AreEqual(reeling.Stagger, b.World.Zombies[reeling.Id].Stagger);
            Assert.AreEqual(reeling.PushX, b.World.Zombies[reeling.Id].PushX);
            Assert.AreEqual(lying.Down, b.World.Zombies[lying.Id].Down);
            Assert.AreEqual(Payload(a), Payload(b));
            for (int i = 0; i < 5; i++)
            {
                TestSupport.Run(a, 1, 0.1);
                TestSupport.Run(b, 1, 0.1);
                Assert.AreEqual(Payload(a), Payload(b), $"after {i + 1} s");
            }
        }

        [Test]
        public void ASaveFromBeforeFightsWereSaved_LoadsWithEveryoneOnTheirFeet()
        {
            GameSession a = Session(8111);
            ZombieState z = Facing(a, 1.3f);
            string save = SaveSerializer.Serialize(a.World, "old", 0);
            StringAssert.DoesNotContain("\"Fight\"", save, "nothing is written for an infected that is in no fight");
            GameSession b = Reload(a);
            ZombieState loaded = b.World.Zombies[z.Id];
            Assert.IsFalse(loaded.IsDown);
            Assert.AreEqual(-1, loaded.WindUpPrey);
            Assert.AreEqual(0f, loaded.WindUp);
        }
    }
}
