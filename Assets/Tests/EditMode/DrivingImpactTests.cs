using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Bodies on a vehicle's bumper: the infected, colonists and the people of the streets (docs/VEHICLE_SYSTEM.md).</summary>
    public sealed class DrivingImpactTests
    {
        private static VehicleState Car(GameSession g, Vec3 at, string kind = "sedan")
        {
            VehicleState v = VehicleService.Create(g.World, TestSupport.Content, TestSupport.Content.Vehicle(kind), at, 0f);
            g.World.Vehicles[v.Id] = v;
            v.Locked = false;
            v.Body = v.Tyres = v.Engine = 90f;
            return v;
        }

        [Test]
        public void ABody_CostsSpeedByMass_AndDentsBySpeed()
        {
            float van = 1f - ImpactRules.SpeedAfter(15f, 2200f, false) / 15f, quad = 1f - ImpactRules.SpeedAfter(15f, 320f, false) / 15f;
            Assert.Less(van, 0.04f, "a van hardly notices one");
            Assert.Greater(quad, 0.15f, "a quad does");
            Assert.Greater(ImpactRules.SpeedAfter(15f, 1350f, true), ImpactRules.SpeedAfter(15f, 1350f, false), "one that lies there costs less");
            Assert.AreEqual(2.5f, ImpactRules.BodyWear(10f, 1350f), 1e-3);
            Assert.Greater(ImpactRules.BodyWear(10f, 320f), ImpactRules.BodyWear(10f, 1350f));
            Assert.Greater(ImpactRules.BodyWear(15f, 1350f), ImpactRules.BodyWear(5f, 1350f));
        }

        [Test]
        public void ACrowd_HoldsTheCarBack_ButNeverMoreThanHalfAG()
        {
            Assert.AreEqual(0f, ImpactRules.Drag(0));
            Assert.Greater(ImpactRules.Drag(6), ImpactRules.Drag(2));
            Assert.AreEqual(ImpactRules.DragMost, ImpactRules.Drag(40));
            // Ten of them in a second stand against more than a car in second gear pulls.
            Assert.Greater(ImpactRules.Drag(10), 4.5f);
        }

        [Test]
        public void Blows_GrowWithSpeed()
        {
            Assert.AreEqual(BodyBlow.None, ImpactRules.BlowAt(0.4f));
            Assert.AreEqual(BodyBlow.Shove, ImpactRules.BlowAt(2f));
            Assert.AreEqual(BodyBlow.Knock, ImpactRules.BlowAt(4f));
            Assert.AreEqual(BodyBlow.Throw, ImpactRules.BlowAt(9f));
            float last = 0f;
            for (float v = 0f; v < 30f; v += 1f)
            {
                float far = ImpactRules.ThrowMetres(v);
                Assert.GreaterOrEqual(far, last, $"at {v} m/s");
                last = far;
            }
            Assert.That(ImpactRules.ThrowMetres(14f), Is.InRange(6f, 14f), "about ten metres at 50 km/h");
        }

        [Test]
        public void WhoIsThrown_NeverFliesUpright_AndComesDownAsTheyFall()
        {
            for (float speed = ImpactRules.ThrowFrom; speed < 30f; speed += 0.5f)
            {
                ImpactRules.Throw(speed, out float flat, out float up);
                float most = 0f, last = 0f;
                for (float t = 0f; t <= 1f; t += 0.02f)
                {
                    float at = ImpactRules.Pitched(flat, t);
                    Assert.GreaterOrEqual(at, 0f);
                    Assert.Less(Math.Abs(at - last), 0.02f * 700f, $"no jerk at {speed} m/s");
                    most = Math.Max(most, at);
                    last = at;
                }
                Assert.GreaterOrEqual(most, 44f, $"the feet leave the ground first at {speed} m/s");
                Assert.AreEqual(0f, ImpactRules.Pitched(flat, 0f), 1e-3f);
                Assert.AreEqual(0f, ImpactRules.Pitched(flat, 1f) % 360f, 0.01f, "it lands as it lies");
                Assert.AreEqual(flat >= ImpactRules.OverFrom, most > 200f, "only a hard throw takes it right over");
            }
            Assert.Greater(ImpactRules.Pitched(8f, 0.5f), ImpactRules.Pitched(5f, 0.5f) + 15f, "the harder the further");
        }

        [Test]
        public void WhoLivesInTheStreets_TurnsOverAsHardAsTheyWereHit()
        {
            // Of them only the place where they come to lie is known, not how fast the car was.
            for (float speed = ImpactRules.ThrowFrom; speed < 40f; speed += 0.5f)
            {
                ImpactRules.Throw(speed, out float flat, out _);
                Assert.AreEqual(flat, ImpactRules.FlatOf(ImpactRules.ThrowMetres(speed)), 0.02f, $"at {speed} m/s");
            }
            Assert.Greater(ImpactRules.Pitched(ImpactRules.FlatOf(ImpactRules.ThrowMetres(4f)), 0.4f), 40f, "one who is only knocked over does not hop on upright");
            Assert.AreEqual(ImpactRules.FlatOf(200f), ImpactRules.FlatOf(1000f), 0.01f);
        }

        [Test]
        public void ACrowdOnTheBumper_IsScattered_EachTheirOwnWay()
        {
            var ways = new List<(float Aside, float Lift, float Askew)>();
            for (long who = 1000; who < 1018; who++)
            {
                ImpactRules.Scatter(who, out float aside, out float lift, out float askew);
                ImpactRules.Scatter(who, out float again, out _, out _);
                Assert.AreEqual(aside, again, "the same body flies the same way");
                Assert.That(aside, Is.InRange(-16f, 16f));
                Assert.That(lift, Is.InRange(0.78f, 1.22f));
                Assert.That(askew, Is.InRange(-35f, 35f));
                ways.Add((aside, lift, askew));
            }
            // Neighbours in the crowd, who come into the world one after the other, part company.
            for (int i = 1; i < ways.Count; i++)
                Assert.Greater(Math.Abs(ways[i].Aside - ways[i - 1].Aside) / 32f + Math.Abs(ways[i].Lift - ways[i - 1].Lift) / 0.44f + Math.Abs(ways[i].Askew - ways[i - 1].Askew) / 70f, 0.2f);
            Assert.Greater(ways.Max(w => w.Aside) - ways.Min(w => w.Aside), 20f);
            Assert.Less(Math.Abs(ways.Average(w => w.Aside)), 6f, "to both sides alike");
        }

        [Test]
        public void TheInfected_AreShoved_KnockedDown_AndKilled_BySpeed()
        {
            GameSession g = TestSupport.NewSession();
            g.Threats.SpawningEnabled = false;
            VehicleState car = Car(g, g.Player.Position + new Vec3(12f, 0f, 0f));
            ZombieState Stand() => g.Zombies.Spawn(car.Position + new Vec3(0f, 0f, 2.6f), "wanderer", DeterministicRandom.Derive(9, "z"));

            ZombieState leaned = Stand();
            float body = car.Body, health = leaned.Health;
            Assert.IsTrue(g.Vehicles.ShoveInfected(car.Id, leaned.Id).Ok);
            Assert.AreEqual(health, leaned.Health, "a shove does no harm");
            Assert.IsFalse(leaned.IsDown);
            Assert.AreEqual(body, car.Body);
            Assert.IsFalse(g.Vehicles.HitInfected(car.Id, leaned.Id, 2f).Ok, "too slow for a blow");

            Assert.IsTrue(g.Vehicles.HitInfected(car.Id, leaned.Id, 4f).Ok);
            Assert.IsTrue(leaned.IsDown && !leaned.IsDead);

            float before = car.Body, tyres = car.Tyres;
            ZombieState fast = Stand();
            Assert.AreEqual("Run down.", g.Vehicles.HitInfected(car.Id, fast.Id, 12f).Message);
            Assert.IsTrue(fast.IsDead);
            Assert.AreEqual(before - 3f, car.Body, 0.05f);
            Assert.Less(car.Tyres, tyres);
        }

        [Test]
        public void AColonist_IsHurt_AndTheDriverIsTold()
        {
            GameSession g = TestSupport.NewSession();
            g.Threats.SpawningEnabled = false;
            ColonistState c = g.World.Colonists.Values.First(x => x.Activity != ColonistActivity.Down);
            c.Recruited = true;
            VehicleState car = Car(g, c.Position + new Vec3(0f, 0f, -3f));
            var said = new List<string>();
            using (g.Events.Subscribe<Notification>(n => said.Add(n.Message)))
            {
                Assert.IsFalse(g.Vehicles.HitPerson(car.Id, c.Id, 1f).Ok, "a nudge hurts nobody");
                float health = c.Vitals.Health;
                Assert.IsTrue(g.Vehicles.HitPerson(car.Id, c.Id, 5f).Ok);
                Assert.Less(c.Vitals.Health, health);
                Assert.IsTrue(said.Any(s => s.Contains(c.Name)), string.Join(" | ", said));
                Assert.AreEqual("Killed.", g.Vehicles.HitPerson(car.Id, c.Id, 14f).Message);
                Assert.AreEqual(ColonistActivity.Down, c.Activity);
                Assert.IsFalse(g.Vehicles.HitPerson(car.Id, c.Id, 14f).Ok, "not again");
            }
        }

        [Test]
        public void AWalker_RunOverSlowly_GetsUpAgainAndRuns()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            Vec3 at = area.Position, from = at + new Vec3(-4f, 0f, 0f);
            Assert.IsFalse(g.Traffic.RunOver(area.Index, from, new Vec3(5f, 0f, 0f)), "5 m/s kills nobody");
            StreetPerson p = g.Traffic.People.Single(x => x.Key == area.Index);
            Assert.AreEqual(StreetMood.Down, p.Mood);
            Assert.IsTrue(p.Hurt);
            Assert.IsFalse(g.World.Outbreak.Taken[area.Index]);
            int infected = g.World.Zombies.Count;
            bool ran = false;
            for (int i = 0; i < 24 && !ran; i++)
            {
                TestSupport.Run(g, .25);
                ran = p.Mood == StreetMood.Flee;
            }
            Assert.IsTrue(ran, $"They ran ({p.Mood})");
            Assert.IsFalse(p.Hurt);
            Assert.AreEqual(infected, g.World.Zombies.Count, "and are no infected");
        }

        [Test]
        public void AWalker_RunOverFast_IsThrownAlongTheRoad_AndStaysDead()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            Vec3 at = area.Position, way = (area.B - area.A).Normalized, cross = new Vec3(way.Z, 0f, -way.X);
            VehicleState car = Car(g, at - cross * 4f);
            var said = new List<string>();
            using (g.Events.Subscribe<Notification>(n => said.Add(n.Message)))
                Assert.AreEqual("Killed.", g.Vehicles.HitWalker(car.Id, area.Index, cross * 14f).Message);
            StreetPerson p = g.Traffic.People.Single(x => x.Key == area.Index);
            Assert.AreEqual(StreetMood.Dead, p.Mood);
            Assert.IsTrue(g.World.Outbreak.Taken[area.Index], "nobody new walks there");
            Vec3 moved = p.At - at;
            Assert.Greater(moved.X * cross.X + moved.Z * cross.Z, 3f, "thrown the way the car went");
            Assert.IsTrue(said.Any(s => s.StartsWith("You have run ") && s.Contains(area.Name)), string.Join(" | ", said));
            Assert.IsFalse(g.Vehicles.HitWalker(car.Id, area.Index, cross * 14f).Ok, "a body in the road is no walker");
            Assert.AreEqual(BodyFall.Thrown, p.Fall);
            Assert.AreEqual(CorpseRules.FallsOnFace(p.Yaw, cross), p.OnFace);
            string look = p.Look;
            Vec3 lies = p.At;
            TestSupport.Run(g, CorpseRules.SettleSeconds + 1.0);
            // The body that stays is the one that was seen to fall: the same person, there, in the same pose.
            CorpseState body = g.World.Corpses.Values.Single(c => c.Look == look);
            Assert.Less(Vec3.DistanceXZ(lies, body.Position), 0.01f);
            Assert.AreEqual((BodyFall.Thrown, CorpseRules.FallsOnFace(p.Yaw, cross)), (body.Fall, body.OnFace));
        }

        [Test]
        public void AColonistKilledByACar_LiesTheWayTheyFell_AlsoAfterLoading()
        {
            GameSession g = TestSupport.NewSession();
            ColonistState c = g.World.Colonists.Values.First();
            VehicleState car = Car(g, c.Position + new Vec3(0f, 0f, -2f));
            c.Yaw = 180f;
            Assert.AreEqual("Killed.", g.Vehicles.HitPerson(car.Id, c.Id, 16f).Message);
            Assert.AreEqual((BodyFall.Thrown, false), (c.Fall, c.FellForward), "struck from the front: on their back");
            GameSession loaded = OutbreakTests.Reload(g);
            foreach (GameSession s in new[] { g, loaded })
            {
                TestSupport.Run(s, CorpseRules.SettleSeconds + 1.5);
                CorpseState body = s.World.Corpses[c.Id];
                Assert.AreEqual((BodyFall.Thrown, false), (body.Fall, body.OnFace));
            }
            Assert.IsTrue(CorpseRules.FallsOnFace(0f, new Vec3(0f, 0f, 1f)), "struck from behind: on their face");
            Assert.IsTrue(CorpseRules.FallsOnFace(90f, new Vec3(1f, 0f, 0f)));
        }

        [Test]
        public void WhoWaitsInTheWay_StepsAside_FurtherAheadOfAFastCarAndOfAHorn()
        {
            const float w = 0.9f, l = 2.2f;
            bool At(float right, float ahead, float speed, bool horn = false) => ImpactRules.InItsWay(right, ahead, speed, w, l, horn);
            Assert.IsTrue(At(0f, 0f, 0f), "it stands on their place");
            Assert.IsFalse(At(0f, l + 1f, 0f), "nobody minds a car that stands beside them");
            Assert.IsTrue(At(0f, l + 1f, 3f));
            Assert.IsFalse(At(0f, 30f, 8f));
            Assert.IsTrue(At(0f, 30f, 8f, true));
            Assert.IsTrue(At(0f, 30f, 16f));
            Assert.IsFalse(At(w + ImpactRules.Berth + 0.1f, 5f, 16f), "it goes past them");
            Assert.IsFalse(At(0f, -l - 1f, 16f), "it has passed");
            foreach (bool left in new[] { false, true })
            {
                float last = 0f;
                for (float right = 0f; right < w + ImpactRules.Berth; right += 0.4f)
                {
                    float to = ImpactRules.Aside(right, left, w);
                    Assert.AreEqual(left, to < 0f);
                    Assert.IsFalse(At(to, 0f, 16f), "clear of it");
                    Assert.Greater(Math.Abs(to), last + 0.2f, "and not in the place of whoever stood further in");
                    last = Math.Abs(to);
                }
            }
            // From the middle of the lane they are out of it well before it is there.
            for (float speed = 1f; speed < 30f; speed += 1f)
            {
                float reach = l;
                while (At(0f, reach + 0.1f, speed)) reach += 0.1f;
                Assert.Greater((reach - l) / speed, w / StreetPerson.RunSpeed + 0.5f, $"at {speed} m/s");
            }
        }

        [Test]
        public void SomebodyInThePath_IsFound_AndNobodyBesideIt()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            Vec3 at = area.Position, ahead = new Vec3(0f, 0f, 1f);
            var car = new Vec3(at.X, g.World.Outbreak == null ? at.Y : GroundAt(g, at), at.Z - 2f);
            Assert.IsTrue(g.Traffic.TryInPath(car, ahead, 1.1f, 2.6f, 0f, out int key, out Vec3 who));
            Assert.AreEqual(area.Index, key);
            Assert.AreEqual(at.X, who.X, 1e-3);
            Assert.IsFalse(g.Traffic.TryInPath(car + new Vec3(40f, 0f, 40f), ahead, 1.1f, 2.6f, 0f, out key, out _) && key == area.Index);
        }

        private static float GroundAt(GameSession g, Vec3 at) => g.Traffic.TryLocate(g.Traffic.Nearby.First(d => Vec3.DistanceXZ(d.Position, at) < .1f).Index, out Vec3 p) ? p.Y : at.Y;

        [Test]
        public void PeopleJumpAside_WhenTheySeeItInTime_AndAHornReachesFurther()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            Vec3 at = area.Position;
            float y = GroundAt(g, at);
            Vec3 way = (area.B - area.A).Normalized, ahead = new Vec3(way.Z, 0f, -way.X);
            const float speed = 12f;
            Vec3 From(float metres) { Vec3 p = at - ahead * metres; return new Vec3(p.X, y, p.Z); }

            // Too close to see it in time: nobody moves.
            g.Traffic.MakeWay(From(4f), ahead * speed, 0.9f, true);
            Assert.IsFalse(g.Traffic.People.Any(p => p.Key == area.Index && p.Mood == StreetMood.Flee));
            // Far beyond what people notice without a horn.
            Assert.AreEqual(0, g.Traffic.MakeWay(From(34f), ahead * speed, 0.9f, false));
            Assert.Greater(g.Traffic.MakeWay(From(34f), ahead * speed, 0.9f, true), 0);
            StreetPerson jumped = g.Traffic.People.Single(p => p.Key == area.Index);
            Assert.AreEqual(StreetMood.Flee, jumped.Mood);
            // They really leave the lane before the car is there.
            TestSupport.Run(g, 2.0);
            Vec3 d = jumped.At - at;
            Assert.Greater(Math.Abs(d.X * ahead.Z - d.Z * ahead.X), 1.2f, "out of its way");
        }

        [Test]
        public void SomebodyThrown_StopsAtAParkedCar_NotAtTheOneThatStruckThem()
        {
            foreach (bool parked in new[] { false, true })
            {
                GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
                g.World.Vehicles.Clear();
                Vec3 at = area.Position, way = (area.B - area.A).Normalized;
                VehicleState car = Car(g, at - way * 3f);
                if (parked) Car(g, at + way * 5f);
                g.Traffic.RunOver(area.Index, car.Position, way * 12f);
                Vec3 lies = g.Traffic.People.Single(p => p.Key == area.Index).At;
                if (parked) Assert.Less(Vec3.DistanceXZ(at, lies), 3.5f, "not through it");
                else Assert.Greater(Vec3.DistanceXZ(at, lies), 5f);
            }
        }

        [Test]
        public void ACarBesideTheWay_DoesNotHoldAThrownBodyUp_AndNobodyComesToLieInOne()
        {
            foreach (bool beside in new[] { true, false })
            {
                GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
                g.World.Vehicles.Clear();
                Vec3 at = area.Position, way = (area.B - area.A).Normalized, right = new Vec3(way.Z, 0f, -way.X);
                float yaw = (float)(Math.Atan2(way.X, way.Z) * 180.0 / Math.PI), thrown = ImpactRules.ThrowMetres(12f);
                VehicleState car = Car(g, at - way * 3f);
                VehicleState parked = Car(g, beside ? at + way * 1f + right * 1.4f : at + way * (thrown + 1.9f));
                parked.Yaw = yaw;
                g.Traffic.RunOver(area.Index, car.Position, way * 12f);
                Vec3 lies = g.Traffic.People.Single(p => p.Key == area.Index).At;
                float flew = Vec3.DistanceXZ(at, lies);
                if (beside) Assert.Greater(flew, thrown * 0.9f, "It passes along the car's side");
                else
                {
                    Assert.Less(flew, thrown - 0.2f, "It ends before the boot");
                    Assert.Greater(flew, thrown - 1.6f, "and not where it was struck");
                }
            }
        }

        [Test]
        public void SomebodyKnockedDown_IsTheSameAfterLoading()
        {
            GameSession g = StreetPanicTests.City(out StreetTraffic.District area);
            g.Traffic.RunOver(area.Index, area.Position + new Vec3(-4f, 0f, 0f), new Vec3(5f, 0f, 0f));
            GameSession loaded = OutbreakTests.Reload(g);
            StreetPerson p = loaded.Traffic.People.Single(x => x.Key == area.Index);
            Assert.IsTrue(p.Hurt);
            // The scream itself is a sound and not saved, so only the one who lies there is compared.
            StreetPerson before = g.Traffic.People.Single(x => x.Key == area.Index);
            for (int i = 0; i < 12; i++)
            {
                TestSupport.Run(g, .5);
                TestSupport.Run(loaded, .5);
                Assert.AreEqual((before.Mood, before.At, before.Hurt), (p.Mood, p.At, p.Hurt), $"apart after {(i + 1) * .5} s");
            }
        }
    }
}
