using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The dead of the streets: people who pass by stop at them, and whoever goes down there comes to lie beside them.</summary>
    public sealed class BodySightTests
    {
        private static CorpseState Body(GameSession g, Vec3 feet, float yaw, double hours = 0)
        {
            var c = new CorpseState
            {
                Id = g.World.Ids.Allocate(), Kind = "wanderer", Position = g.World.Layout.Ground(feet.X, feet.Z), Yaw = yaw, Place = "town",
                DiedAt = g.Now - hours * g.World.Clock.SecondsPerGameHour
            };
            g.World.AddCorpse(c);
            return c;
        }

        private static BodySight.Lies Lying(float x, float z, float yaw, double since = 0) =>
            new BodySight.Lies(new CorpseState { Position = new Vec3(x, 0f, z), Yaw = yaw, DiedAt = since });

        /// <summary>The least distance on the plan between a place and a body, from its feet to its head.</summary>
        private static float Clear(CorpseState c, Vec3 at) =>
            WorldLayout.DistanceToSegmentXZ(at.X, at.Z, c.Position, c.Position + CorpseRules.Along(c) * CorpseRules.Length, out _);

        private static float Apart(Vec3 a, Vec3 alongA, Vec3 b, Vec3 alongB)
        {
            float least = float.MaxValue;
            for (float i = .15f; i < CorpseRules.Length; i += .1f)
                for (float j = .15f; j < CorpseRules.Length; j += .1f)
                    least = Math.Min(least, Vec3.DistanceXZ(a + alongA * i, b + alongB * j));
            return least;
        }

        /// <summary>A crossing with its walker on the way, and a body across it six metres before them.</summary>
        private static GameSession Met(out StreetTraffic.District area, out CorpseState body)
        {
            GameSession g = StreetPanicTests.City(out area, OutbreakMode.Off);
            StreetTraffic.District one = area;
            for (int i = 0; i < 1200 && !(one.Walking && Left(one) > 7f); i++) TestSupport.Run(g, .1, .05);
            Assert.IsTrue(area.Walking, "They set out");
            Vec3 way = ((area.Returning ? area.A : area.B) - area.Position).Normalized;
            Vec3 at = area.Position + way * 6f;
            body = Body(g, at - new Vec3(way.Z, 0f, -way.X) * .9f, (float)(Math.Atan2(-way.Z, way.X) * 180 / Math.PI));
            return g;
        }

        private static float Left(StreetTraffic.District area) => Vec3.DistanceXZ(area.Position, area.Returning ? area.A : area.B);

        [Test]
        public void WhoeverMeetsABody_StopsShortOfIt_Looks_AndGoesOn()
        {
            GameSession g = Met(out StreetTraffic.District area, out CorpseState body);
            double fell = g.Now;
            for (int i = 0; i < 200 && area.LookedAt < fell; i++) g.Update(.05);
            Assert.GreaterOrEqual(area.LookedAt, fell, "They stop");
            Vec3 stood = area.Position;
            Assert.Greater(Clear(body, stood), 2.5f, "Well before it");
            Assert.Less(Vec3.DistanceXZ(area.LooksAt, body.Position), CorpseRules.Length, "They look at it");
            bool returning = area.Returning != area.TurnedBack;
            TestSupport.Run(g, BodySight.LookSeconds - .5, .05);
            Assert.IsTrue(area.Looking(g.Now));
            Assert.AreEqual(stood, area.Position, "They stand while they look");
            float nearest = float.MaxValue;
            for (int i = 0; i < 600 && (i < 40 || area.Walking); i++)
            {
                g.Update(.05);
                nearest = Math.Min(nearest, Clear(body, area.Position));
            }
            Assert.IsFalse(area.Walking, "Nobody is left standing in the road");
            Assert.AreEqual(area.TurnedBack ? !returning : returning, area.Progress <= 0f, "Over the road, or back to where they came from");
            Assert.Greater(nearest, .45f, "Never over the body");
        }

        [Test]
        public void WhoRunsFromBesideABody_WaitsAtTheKerbAgain_AndNotBesideIt()
        {
            GameSession g = Met(out StreetTraffic.District area, out CorpseState body);
            // One they have seen before: they pass it, and are off their line while they do.
            body.DiedAt = OutbreakState.Never;
            float off = 0f;
            for (int i = 0; i < 400 && area.Walking && off < .4f; i++)
            {
                g.Update(.05);
                off = WorldLayout.DistanceToSegmentXZ(area.Position.X, area.Position.Z, area.A, area.B, out _);
            }
            Assert.GreaterOrEqual(off, .4f, "They go round it");
            g.EmitNoise(g.Player.Position, 80, "gunshot");
            for (int i = 0; i < 40 && area.Panic == null; i++) g.Update(.05);
            Assert.IsNotNull(area.Panic, "They run");
            for (int i = 0; i < 3000 && area.Panic != null; i++) TestSupport.Run(g, .25, .25);
            Assert.IsNull(area.Panic, "And come back when it is over");
            Assert.IsFalse(area.Walking);
            Assert.AreEqual(area.Progress > .5f ? area.B : area.A, area.Position);
        }

        [Test]
        public void SomeTurnBack_AndOthersCrossOver()
        {
            int back = 0;
            for (int who = 0; who < 400; who++) back += BodySight.TurnsBack(20261107, who, 1234.5) ? 1 : 0;
            Assert.AreEqual(BodySight.TurnBack, back / 400f, .08f);
            Assert.AreEqual(BodySight.TurnsBack(7, 3, 99.0), BodySight.TurnsBack(7, 3, 99.0));
        }

        [Test]
        public void OneOldBody_DoesNotEmptyTheStreetForGood()
        {
            GameSession g = Met(out StreetTraffic.District area, out _);
            TestSupport.Run(g, 30, .1);
            double looked = area.LookedAt;
            Assert.Greater(looked, 0);
            // As far apart as the lights and the longest wait allow.
            TestSupport.Run(g, BodySight.WarySeconds + 5, .1);
            bool walked = false;
            for (int i = 0; i < 2400 && !walked; i++)
            {
                TestSupport.Run(g, .1, .1);
                walked = area.Walking;
            }
            Assert.IsTrue(walked, "They cross again");
            Assert.AreEqual(looked, area.LookedAt, "And do not stop at the same body twice");
        }

        [Test]
        public void TheSightOfABody_IsSaved_AndGoesOnTheSame()
        {
            GameSession g = Met(out StreetTraffic.District area, out _);
            double fell = g.Now;
            for (int i = 0; i < 200 && area.LookedAt < fell; i++) g.Update(.05);
            TestSupport.Run(g, 1, .05);
            GameSession copy = OutbreakTests.Reload(g);
            copy.Threats.SpawningEnabled = g.Threats.SpawningEnabled;
            StreetTraffic.District same = copy.Traffic.Districts[area.Index];
            Assert.AreEqual((area.LookedAt, area.TurnedBack, area.Position), (same.LookedAt, same.TurnedBack, same.Position));
            for (int i = 0; i < 30; i++)
            {
                TestSupport.Run(g, 1, .05);
                TestSupport.Run(copy, 1, .05);
                Assert.AreEqual(area.Position, same.Position, $"{i} s after the load");
            }
            Assert.AreEqual(OutbreakTests.Payload(g), OutbreakTests.Payload(copy));

            // A game saved before anybody minded the dead has nothing about it.
            GameSession none = StreetPanicTests.City(out _, OutbreakMode.Off);
            Assert.IsFalse(CorpseTests.Payload(none).Contains("\"Looked\""));
            Assert.IsEmpty(OutbreakTests.Reload(none).World.Outbreak.Looked);
        }

        [Test]
        public void WhoCrossesTheMiddleJunction_StopsAtABodyToo()
        {
            GameSession g = OutbreakTests.StandAt(OutbreakTests.Start(OutbreakMode.Off, 20261107, .25f), new Vec3(1379, 0, 6956));
            ColonistState someone = g.World.Colonists.Values.Single(c => c.SeedKey == NorthbridgeJunction.Walker(1));
            Vec3 b = NorthbridgeJunction.Pavement(1, true);
            for (int i = 0; i < 2400 && !(someone.HasMoveTarget && Vec3.DistanceXZ(someone.Position, someone.MoveTarget) is float left && left > 7f && left < Vec3.DistanceXZ(someone.Anchor, b) - 1f); i++)
                TestSupport.Run(g, .1, .05);
            Assert.IsTrue(someone.HasMoveTarget, "They cross");
            Vec3 way = (someone.MoveTarget - someone.Position).Normalized;
            CorpseState body = Body(g, someone.Position + way * 6f, 0f);
            for (int i = 0; i < 200 && !g.Colony.LooksAtBody(someone); i++) g.Update(.05);
            Assert.IsTrue(g.Colony.LooksAtBody(someone));
            Assert.AreEqual("Looking at the body", someone.Status);
            Assert.Greater(Clear(body, someone.Position), 1.5f);
            Vec3 stood = someone.Position;
            TestSupport.Run(g, BodySight.LookSeconds - .5, .05);
            Assert.AreEqual(stood, someone.Position);
            TestSupport.Run(g, 20, .05);
            Assert.Less(Math.Min(Vec3.DistanceXZ(someone.Position, someone.Anchor), Vec3.DistanceXZ(someone.Position, b)), .7f, "Off the road again: " + someone.Status);
        }

        [Test]
        public void WhoCrossesTheMiddleJunction_WalksRoundABodyTheyHaveSeen()
        {
            GameSession g = OutbreakTests.StandAt(OutbreakTests.Start(OutbreakMode.Off, 20261107, .25f), new Vec3(1379, 0, 6956));
            ColonistState someone = g.World.Colonists.Values.Single(c => c.SeedKey == NorthbridgeJunction.Walker(1));
            Vec3 a = someone.Anchor, b = NorthbridgeJunction.Pavement(1, true);
            CorpseState body = Body(g, Vec3.Lerp(a, b, .5f), 0f);
            body.DiedAt = OutbreakState.Never;
            float nearest = float.MaxValue, before = Vec3.DistanceXZ(someone.Position, b);
            for (int i = 0; i < 4800 && Vec3.DistanceXZ(someone.Position, b) > .7f; i++)
            {
                g.Update(.05);
                nearest = Math.Min(nearest, Clear(body, someone.Position));
                Assert.IsFalse(g.Colony.LooksAtBody(someone), "It is no news");
            }
            Assert.Greater(before, 8f, "They began on this side");
            Assert.Less(Vec3.DistanceXZ(someone.Position, b), .7f, "Over the road: " + someone.Status);
            Assert.Greater(nearest, .4f, "And not over the body");
        }

        [Test]
        public void TheyPassABodyByTheShorterWayRound_AndAreBackOnTheirLine()
        {
            Vec3 a = new Vec3(0f, 0f, 0f), b = new Vec3(0f, 0f, 14f);
            // Across the line, its head two thirds of the way to the right (+X).
            var across = new List<BodySight.Lies> { Lying(-.4f, 7f, -90f) };
            Vec3 way = across[0].Head - across[0].Feet;
            Assert.Greater(Math.Abs(way.X), 1.5f, "It lies across");
            float most = 0f, before = 0f;
            for (float along = 0f; along <= 14f; along += .05f)
            {
                float off = BodySight.Aside(across, a, b, along);
                Assert.Less(Math.Abs(off - before), .12f, $"Nobody jumps aside, at {along} m");
                before = off;
                if (Math.Abs(off) > Math.Abs(most)) most = off;
            }
            Assert.AreEqual(0f, BodySight.Aside(across, a, b, 0f));
            Assert.AreEqual(0f, BodySight.Aside(across, a, b, 14f));
            Assert.AreEqual(Math.Sign(-way.X), Math.Sign(most), "Round the feet, which is nearer");
            Assert.LessOrEqual(Math.Abs(most), BodySight.MostAside);
            Assert.GreaterOrEqual(Math.Abs(most), BodySight.Berth);
            Assert.AreEqual(0f, BodySight.Aside(new List<BodySight.Lies> { Lying(4f, 7f, 90f) }, a, b, 7f), "One beside the way is in nobody's way");
        }

        [Test]
        public void OnlyABodyOnTheWay_ThatTheyHaveNotSeen_IsNews()
        {
            Vec3 a = new Vec3(0f, 0f, 0f), b = new Vec3(0f, 0f, 14f);
            var bodies = new List<BodySight.Lies> { Lying(0f, 9f, 0f, 100) };
            Assert.IsFalse(BodySight.News(bodies, new Vec3(0f, 0f, 1f), a, b, true, 0, null, out _), "Too far off for somebody who walks");
            Assert.IsTrue(BodySight.News(bodies, new Vec3(0f, 0f, 6f), a, b, true, 0, null, out Vec3 seen));
            Assert.AreEqual(bodies[0].Middle, seen);
            Assert.IsTrue(BodySight.News(bodies, a, a, b, false, 0, null, out _), "From the curb they see all of the crossing");
            Assert.IsFalse(BodySight.News(bodies, a, a, b, false, 100, null, out _), "No news any more");
            Assert.IsFalse(BodySight.News(bodies, a, a, b, false, 0, (from, to) => true, out _), "Behind a wall");
        }

        [Test]
        public void PeopleOfTheStreet_ComeToLieBesideEachOther()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area, OutbreakMode.Off);
            // Somebody lies already where the walker is run over, and the same way.
            CorpseState first = Body(g, area.Position + new Vec3(0, 0, ImpactRules.ThrowMetres(18)), 180f);
            Assert.IsTrue(g.Traffic.RunOver(area.Index, area.Position - new Vec3(0, 0, 2), new Vec3(0, 0, 18)));
            StreetPerson struck = area.Panic;
            Assert.IsNotNull(struck);
            Assert.Less(Vec3.DistanceXZ(first.Position, struck.At), CorpseRules.Length, "Thrown to where the other lies");
            Assert.Greater(Apart(first.Position, CorpseRules.Along(first), struck.At, CorpseRules.Along(struck.Yaw, struck.OnFace)), .35f);
        }

        [Test]
        public void NobodyMakesRoomForTheDead_InAParkedCar()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area, OutbreakMode.Off);
            Vec3 lands = area.Position + new Vec3(0, 0, ImpactRules.ThrowMetres(18));
            // Cars stand on both sides of where they are thrown to, and somebody lies between them.
            foreach (float side in new[] { -1.45f, 1.45f })
            {
                VehicleState car = VehicleService.Create(g.World, TestSupport.Content, TestSupport.Content.Vehicle("sedan"), lands + new Vec3(side, 0, 0), 0);
                g.World.Vehicles[car.Id] = car;
            }
            Body(g, lands, 180f);
            Assert.IsTrue(g.Traffic.RunOver(area.Index, area.Position - new Vec3(0, 0, 2), new Vec3(0, 0, 18)));
            Assert.Less(Math.Abs(area.Panic.At.X - lands.X), 1.45f - .95f + .01f, "Beside the car and not under it");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ASettler_ComesToLieBesideTheDead(bool byCar)
        {
            GameSession s = CorpseTests.Session(9130);
            Vec3 p = s.Player.Position;
            ColonistState c = s.World.Colonists.Values.First();
            c.Recruited = true;
            c.Position = p + new Vec3(6, 0, 0);
            c.Yaw = 30f;
            CorpseState lies = CorpseTests.Body(s, 6f);
            lies.Yaw = 30f;
            if (byCar)
            {
                VehicleState car = VehicleService.Create(s.World, TestSupport.Content, TestSupport.Content.Vehicle("sedan"), c.Position + new Vec3(0, 0, -3), 0);
                s.World.Vehicles[car.Id] = car;
                Assert.AreEqual("Killed.", s.Vehicles.HitPerson(car.Id, c.Id, 25).Message);
            }
            else s.Colony.DamageColonist(c.Id, 1000f, "a fall");
            Assert.AreEqual(ColonistActivity.Down, c.Activity);
            Assert.Greater(Apart(lies.Position, CorpseRules.Along(lies), c.Position, CorpseRules.Along(c.Yaw, c.FellForward)), .35f);
            Assert.LessOrEqual(Vec3.DistanceXZ(c.Position, lies.Position), CorpseRules.MostAside + .01f);
        }
    }
}
