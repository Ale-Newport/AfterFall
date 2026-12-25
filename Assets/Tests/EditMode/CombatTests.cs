using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Events;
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
            s.Zombies.ColonistHit += (id, dmg) => hurt.Add(id);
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
