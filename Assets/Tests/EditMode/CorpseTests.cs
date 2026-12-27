using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The dead: they stay, they lie as they died, and there are never too many of them.</summary>
    public class CorpseTests
    {
        internal static GameSession Session(int seed)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            s.World.Settings.Nerves = false;
            s.World.Settings.XpRate = 0f;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            return s;
        }

        internal static GameSession Reload(GameSession s)
        {
            WorldState w = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "dead", 0), TestSupport.Content, new List<string>());
            var loaded = new GameSession(TestSupport.Content, w);
            loaded.Threats.SpawningEnabled = s.Threats.SpawningEnabled;
            return loaded;
        }

        internal static string Payload(GameSession s) => Newtonsoft.Json.Linq.JObject.Parse(SaveSerializer.Serialize(s.World, "dead", 0))["payload"]["World"].ToString();

        /// <summary>An infected <paramref name="distance"/> metres east of the survivor, facing them.</summary>
        internal static ZombieState Facing(GameSession s, float distance, string archetype = "wanderer")
        {
            Vec3 p = s.Player.Position;
            ZombieState z = s.Zombies.Spawn(new Vec3(p.X + distance, p.Y, p.Z), archetype, new DeterministicRandom(1));
            z.Yaw = -90f;
            return z;
        }

        /// <summary>A body <paramref name="distance"/> metres east of the survivor that has lain there for <paramref name="hours"/> game hours.</summary>
        internal static CorpseState Body(GameSession s, float distance, double hours = 0, string kind = "wanderer")
        {
            Vec3 p = s.Player.Position;
            var c = new CorpseState
            {
                Id = s.World.Ids.Allocate(), Kind = kind, Position = new Vec3(p.X + distance, p.Y, p.Z), Place = "town",
                DiedAt = s.Now - hours * s.World.Clock.SecondsPerGameHour
            };
            s.World.AddCorpse(c);
            return c;
        }

        private static CorpseState Killed(GameSession s, ZombieState z, Vec3 from, HitImpact impact)
        {
            Assert.IsTrue(s.Zombies.Damage(z.Id, 1000f, from, impact));
            TestSupport.Run(s, CorpseRules.SettleSeconds + 0.2, 0.1);
            return s.World.Corpses[z.Id];
        }

        /// <summary>The least distance between two bodies from ankles to neck.</summary>
        private static float Apart(CorpseState a, CorpseState b)
        {
            float least = float.MaxValue;
            for (float i = 0.15f; i < CorpseRules.Length; i += 0.1f)
                for (float j = 0.15f; j < CorpseRules.Length; j += 0.1f)
                    least = Math.Min(least, Vec3.DistanceXZ(a.Position + CorpseRules.Along(a) * i, b.Position + CorpseRules.Along(b) * j));
            return least;
        }

        [Test]
        public void KilledOnOneSpot_TheyLieBesideEachOther_NotInEachOther()
        {
            GameSession s = Session(9120);
            Vec3 p = s.Player.Position;
            var bodies = new List<CorpseState>();
            for (int i = 0; i < 3; i++) bodies.Add(Killed(s, Facing(s, 6f), p, new HitImpact { Kind = HitKind.Stab }));
            Assert.AreEqual(p.X + 6f, bodies[0].Position.X, 1e-3f, "the first lies where it fell");
            for (int i = 0; i < 3; i++)
            {
                Assert.LessOrEqual(Vec3.DistanceXZ(bodies[i].Position, bodies[0].Position), CorpseRules.MostAside + 0.01f);
                for (int j = 0; j < i; j++) Assert.Greater(Apart(bodies[i], bodies[j]), 0.35f, $"{i} and {j}");
            }
            // Two that die in the same moment make room for each other too.
            ZombieState a = Facing(s, 12f), b = Facing(s, 12f);
            s.Zombies.Damage(a.Id, 1000f, p, new HitImpact { Kind = HitKind.Stab });
            s.Zombies.Damage(b.Id, 1000f, p, new HitImpact { Kind = HitKind.Stab });
            TestSupport.Run(s, CorpseRules.SettleSeconds + 0.2, 0.1);
            Assert.Greater(Apart(s.World.Corpses[a.Id], s.World.Corpses[b.Id]), 0.35f);
        }

        [Test]
        public void FinishedOffOnTheGround_ItStaysWhereItLies_AlsoBesideAnotherBody()
        {
            foreach (float off in new[] { 0f, 0.15f, 0.3f, 0.45f })
            {
                GameSession s = Session(9121);
                Vec3 p = s.Player.Position;
                Killed(s, Facing(s, 1f), p, new HitImpact { Kind = HitKind.Stab });
                ZombieState z = Facing(s, 1f);
                z.Position += new Vec3(0f, 0f, off);
                z.Down = ZombieSystem.DownSeconds;
                z.Health = 1f;
                Vec3 lies = z.Position;
                Assert.IsTrue(s.Stomp(z.Id).Ok);
                Assert.IsTrue(z.IsDead);
                Assert.AreEqual(lies, z.Position, $"{off} m beside the other, it does not slide out from under the boot");
                TestSupport.Run(s, CorpseRules.SettleSeconds + 0.2, 0.1);
                Assert.AreEqual(lies, s.World.Corpses[z.Id].Position);

                ZombieState crawler = Facing(s, 1f, InfectedKinds.Crawler);
                crawler.Position += new Vec3(0f, 0f, off);
                lies = crawler.Position;
                Assert.IsTrue(s.Zombies.Damage(crawler.Id, 1000f, p, new HitImpact { Kind = HitKind.Blunt }));
                Assert.AreEqual(lies, crawler.Position, "one that crawls lies already");
            }
        }

        [Test]
        public void KnockedDownWhereOthersLie_ItComesDownBesideThem_AndIsFinishedThere()
        {
            GameSession s = Session(9122);
            Vec3 p = s.Player.Position;
            Killed(s, Facing(s, 1.6f), p, new HitImpact { Kind = HitKind.Stab });
            for (int i = 0; i < 2; i++)
            {
                ZombieState z = Facing(s, 1f);
                s.Zombies.Push(z.Id, p, new HitImpact { Kind = HitKind.Shove, Force = 0.6f, KnockdownChance = 1f, ByPlayer = true });
                Assert.IsTrue(z.IsDown);
                Assert.LessOrEqual(new Vec3(z.PushX, 0f, z.PushZ).Magnitude, 0.6f + CorpseRules.MostAside + 0.01f);
                TestSupport.Run(s, 1.0, 0.1);
                Vec3 lies = z.Position;
                z.Health = 1f;
                Assert.IsTrue(s.Zombies.Damage(z.Id, 5f, p, new HitImpact { Kind = HitKind.Stomp, ByPlayer = true }));
                Assert.AreEqual(lies, z.Position);
                TestSupport.Run(s, CorpseRules.SettleSeconds + 0.2, 0.1);
                foreach (CorpseState c in s.World.Corpses.Values)
                    if (c.Id != z.Id) Assert.Greater(Apart(s.World.Corpses[z.Id], c), 0.35f);
            }
            Assert.AreEqual(3, s.World.Corpses.Count);

            // With nobody about, a blow throws it as far as ever.
            foreach (EntityId id in s.World.Corpses.Keys.ToList()) s.World.RemoveCorpse(id);
            ZombieState alone = Facing(s, 1f);
            s.Zombies.Push(alone.Id, p, new HitImpact { Kind = HitKind.Shove, Force = 0.6f, KnockdownChance = 1f, ByPlayer = true });
            Assert.AreEqual(0.6f, alone.PushX, 1e-3f);
            Assert.AreEqual(0f, alone.PushZ, 1e-3f);
        }

        [Test]
        public void WhereAWallIsInTheWay_ABodyStaysOnItsSide()
        {
            Vec3 along = new Vec3(0f, 0f, 1f), feet = new Vec3(10f, 0f, 10f);
            var others = new List<(Vec3, Vec3)> { (feet, along) };
            Vec3 at = CorpseRules.Beside(feet, along, others, to => to.X > 10.1f ? new Vec3(10.1f, 0f, to.Z) : to);
            Assert.Less(at.X, 10f - CorpseRules.LieApart + 0.01f, "it falls to the free side");
            Assert.AreEqual(feet, CorpseRules.Beside(feet, along, others, _ => feet), "shut in, it lies where it fell");
            Assert.AreEqual(feet, CorpseRules.Beside(feet, along, new List<(Vec3, Vec3)> { (feet + new Vec3(2f, 0f, 0f), along) }, to => to), "there is room");
        }

        [Test]
        public void AKilledInfected_BecomesABodyThatStays()
        {
            GameSession s = Session(9101);
            ZombieState z = Facing(s, 6f);
            s.Zombies.Damage(z.Id, 1000f, s.Player.Position);
            TestSupport.Run(s, 1.0, 0.1);
            Assert.IsTrue(s.World.Zombies.ContainsKey(z.Id), "it still falls");
            Assert.IsEmpty(s.World.Corpses);
            TestSupport.Run(s, 2.4, 0.1);
            Assert.IsFalse(s.World.Zombies.ContainsKey(z.Id));
            CorpseState c = s.World.Corpses[z.Id];
            Assert.AreEqual(z.Position, c.Position);
            Assert.AreEqual(z.Yaw, c.Yaw);
            Assert.AreEqual("wanderer", c.Kind);
            Assert.IsNotEmpty(c.Place);
            Assert.AreEqual(s.Now - CorpseRules.SettleSeconds, c.DiedAt, 0.5);
            TestSupport.Run(s, 300, 0.5);
            Assert.IsTrue(s.World.Corpses.ContainsKey(z.Id), "long after the old forty-five seconds");
        }

        [Test]
        public void ABodyLies_AsItDied()
        {
            GameSession s = Session(9102);
            Vec3 p = s.Player.Position, behind = new Vec3(p.X + 20f, p.Y, p.Z);
            CorpseState shot = Killed(s, Facing(s, 6f), p, new HitImpact { Kind = HitKind.Shot, Zone = HitZone.Head });
            Assert.AreEqual(BodyFall.Dropped, shot.Fall);
            Assert.IsFalse(shot.OnFace, "struck from the front it goes over backwards");
            CorpseState stabbed = Killed(s, Facing(s, 6f), behind, new HitImpact { Kind = HitKind.Stab });
            Assert.AreEqual(BodyFall.Toppled, stabbed.Fall);
            Assert.IsTrue(stabbed.OnFace, "struck from behind it goes down on its face");
            Assert.AreEqual(BodyFall.Thrown, Killed(s, Facing(s, 6f), p, new HitImpact { Kind = HitKind.Blast }).Fall);

            var car = s.World.Vehicles.Values.First();
            ZombieState z = Facing(s, 6f);
            s.Vehicles.HitInfected(car.Id, z.Id, 20f);
            TestSupport.Run(s, CorpseRules.SettleSeconds + 0.2, 0.1);
            Assert.AreEqual(BodyFall.Crushed, s.World.Corpses[z.Id].Fall);

            // One knocked down on its back and finished there stays on its back, whoever finishes it from where.
            z = Facing(s, 6f);
            s.Zombies.Push(z.Id, p, new HitImpact { Kind = HitKind.Shove, Force = 1f, KnockdownChance = 1f });
            Assert.IsTrue(z.IsDown);
            Assert.IsFalse(Killed(s, z, behind, new HitImpact { Kind = HitKind.Stomp, Zone = HitZone.Head }).OnFace);
            Assert.AreEqual(BodyFall.Toppled, s.World.Corpses[z.Id].Fall);
        }

        [Test]
        public void Bodies_AndTheFall_AreSavedAndEvolveTheSame()
        {
            GameSession s = Session(9103);
            Vec3 p = s.Player.Position;
            Killed(s, Facing(s, 6f), p, new HitImpact { Kind = HitKind.Shot, Zone = HitZone.Head });
            ZombieState falling = Facing(s, 8f);
            s.Zombies.Damage(falling.Id, 1000f, p, new HitImpact { Kind = HitKind.Blast });
            GameSession t = Reload(s);
            Assert.AreEqual(Payload(s), Payload(t));
            CorpseState a = s.World.Corpses.Values.First(), b = t.World.Corpses[a.Id];
            Assert.AreEqual(a.Position, b.Position);
            Assert.AreEqual(a.Fall, b.Fall);
            Assert.AreEqual(a.OnFace, b.OnFace);
            Assert.AreEqual(a.DiedAt, b.DiedAt);
            TestSupport.Run(s, 10, 0.1);
            TestSupport.Run(t, 10, 0.1);
            Assert.AreEqual(2, t.World.Corpses.Count);
            Assert.AreEqual(Payload(s), Payload(t));
        }

        [Test]
        public void AnOldSavesDead_BecomeBodiesToo()
        {
            GameSession s = Session(9104);
            ZombieState z = Facing(s, 6f);
            z.Health = 0f;
            z.Mode = ZombieMode.Dead;
            z.DeadTime = 40f;
            GameSession t = Reload(s);
            TestSupport.Run(t, 0.3, 0.1);
            Assert.IsTrue(t.World.Corpses.ContainsKey(z.Id));
        }

        [Test]
        public void Bodies_GoAfterThreeDays_ButNeverInSightOrBesideTheSurvivor()
        {
            GameSession s = Session(9105);
            CorpseState far = Body(s, 60f, CorpseRules.KeepHours + 1), near = Body(s, 8f, CorpseRules.KeepHours + 1), young = Body(s, 60f, CorpseRules.KeepHours - 2);
            s.PlaceInView = at => true;
            TestSupport.Run(s, 5, 0.1);
            Assert.AreEqual(3, s.World.Corpses.Count, "none while they can be seen");
            s.PlaceInView = at => false;
            TestSupport.Run(s, 5, 0.1);
            Assert.IsFalse(s.World.Corpses.ContainsKey(far.Id));
            Assert.IsTrue(s.World.Corpses.ContainsKey(near.Id), "not beside the survivor, looking or not");
            Assert.IsTrue(s.World.Corpses.ContainsKey(young.Id));
        }

        [Test]
        public void TooManyBodies_TheOldestGoFirst()
        {
            GameSession s = Session(9106);
            var ids = new List<EntityId>();
            for (int i = 0; i < CorpseRules.MostInSquare + 5; i++) ids.Add(Body(s, 400f, 10.0 - i * 0.1).Id);
            TestSupport.Run(s, 10, 0.1);
            Assert.AreEqual(CorpseRules.MostInSquare, s.World.Corpses.Count);
            for (int i = 0; i < 5; i++) Assert.IsFalse(s.World.Corpses.ContainsKey(ids[i]), "the oldest " + i);

            // And over the whole world.
            for (int i = 0; i < CorpseRules.MostBodies; i++) Body(s, 600f + 64f * (i % 10), 1.0 + i * 0.01);
            TestSupport.Run(s, 80, 0.25);
            Assert.AreEqual(CorpseRules.MostBodies, s.World.Corpses.Count);
        }

        [Test]
        public void ASettlerWhoDies_IsABodyWithTheirName()
        {
            GameSession s = Session(9107);
            ColonistState c = s.World.Colonists.Values.First();
            c.Recruited = true;
            c.Vitals.Health = 0f;
            s.Colony.Down(c, "injuries");
            GameSession t = Reload(s);
            foreach (GameSession g in new[] { s, t })
            {
                TestSupport.Run(g, 1, 0.1);
                Assert.IsTrue(g.World.Colonists.ContainsKey(c.Id), "still falling");
                TestSupport.Run(g, 4, 0.1);
                Assert.IsFalse(g.World.Colonists.ContainsKey(c.Id));
                CorpseState body = g.World.Corpses[c.Id];
                Assert.AreEqual(c.Name, body.Name);
                Assert.IsFalse(body.WasInfected);
                Assert.IsNotEmpty(body.Look);
            }
            Assert.IsFalse(Reload(s).World.Colonists.ContainsKey(c.Id), "nobody makes them again");
        }

        [Test]
        public void ABody_LiesFromItsFeetTheWayItFell()
        {
            var c = new CorpseState { Position = new Vec3(10, 0, 10), Yaw = 90f, OnFace = true };
            Assert.AreEqual(10f + CorpseRules.Length * 0.5f, CorpseRules.Middle(c).X, 0.01f);
            c.OnFace = false;
            Assert.AreEqual(10f - CorpseRules.Length * 0.5f, CorpseRules.Middle(c).X, 0.01f);
            Assert.AreEqual(10f, CorpseRules.Middle(c).Z, 0.01f);
        }
    }
}
