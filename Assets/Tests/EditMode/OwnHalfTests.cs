using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The own half of a wide street, once something happens in it: the survivor's car, somebody who parks, the infected, a save.</summary>
    public sealed class OwnHalfTests
    {
        // A main road ten metres wide in the town on the coast, that local cars use both ways.
        private static readonly Vec3 Town = new Vec3(1000f, 0f, 3757f);

        // The town, looked at from above, so that nobody has to brake for the survivor.
        private static GameSession Above(OutbreakMode mode = OutbreakMode.Off)
        {
            GameSession g = OutbreakTests.StandAt(OutbreakTests.Start(mode), Town);
            g.Player.Position += new Vec3(0f, 60f, 0f);
            for (int i = 0; i < 160; i++) Step(g, .25);
            return g;
        }

        private static void Step(GameSession g, double dt)
        {
            g.World.Clock.Advance(dt);
            g.Traffic.Step(dt);
        }

        private static IEnumerable<StreetTraffic.Car> Near(GameSession g, float radius = 200f) =>
            g.Traffic.NearbyCars.Where(c => Vec3.DistanceXZ(c.Vehicle.Position, g.Player.Position) < radius);

        private static Vec3 RightOf(StreetTraffic.Car car) => new Vec3(car.Forward.Z, 0f, -car.Forward.X);

        // A car well over on its own half that stays there for the next metres, with nobody before it.
        private static StreetTraffic.Car OnItsHalf(GameSession g)
        {
            for (int i = 0; i < 4000; i++)
            {
                Step(g, .1);
                foreach (StreetTraffic.Car car in Near(g, 120f))
                {
                    if (car.Right < 1f || car.Speed < 8f || car.Nerve != null) continue;
                    bool stays = true;
                    double at = 0;
                    while (at < car.Route.Period && Math.Abs(Along(car.Route, at) - car.Metres) > 2.5f) at += .25;
                    for (int on = 1; on <= 6 && stays; on++)
                    {
                        car.Route.Sample(at + on, out Vec3 way, out _);
                        stays = way.X * car.Forward.X + way.Z * car.Forward.Z > .998f;
                    }
                    if (stays) return car;
                }
            }
            Assert.Fail("No car on its own half of the road");
            return null;
        }

        private static float Along(StreetTraffic.Circuit round, double time)
        {
            round.Sample(time, out _, out float metres);
            return metres;
        }

        private static VehicleState Put(GameSession g, Vec3 at, Vec3 way)
        {
            var v = new VehicleState { Id = g.World.Ids.Allocate(), DefId = "sedan", SeedKey = "test:" + g.World.Vehicles.Count, Position = at, Yaw = (float)(Math.Atan2(way.X, way.Z) * 180 / Math.PI) };
            g.World.Vehicles.Add(v.Id, v);
            return v;
        }

        [Test]
        public void TheSurvivorsCar_IsMetByDriversOnTheirOwnHalf()
        {
            foreach (bool behind in new[] { false, true })
            {
                GameSession g = Above();
                string key = OnItsHalf(g).Vehicle.SeedKey;
                // The same street once more, without the survivor's car.
                GameSession empty = OutbreakTests.Reload(g);
                StreetTraffic.Car car = Near(g).First(c => c.Vehicle.SeedKey == key), alone = Near(empty).First(c => c.Vehicle.SeedKey == key);
                // Towards it on the other half, or after it in the same lane.
                Vec3 way = car.Forward, start = car.Vehicle.Position;
                float half = car.Right;
                Vec3 at = behind ? start - way * 14f : start + way * 60f - RightOf(car) * 3.7f;
                VehicleState own = Put(g, at, behind ? way : way * -1f);
                g.Player.VehicleId = own.Id;
                Assert.IsTrue(g.Player.InVehicle);
                float least = float.MaxValue, driven = 0f, behindBy = 0f;
                for (int i = 0; i < 60; i++)
                {
                    at += way * (behind ? car.Speed * .1f : -.8f);
                    own.Position = at = new Vec3(at.X, car.Vehicle.Position.Y, at.Z);
                    g.Player.Position = empty.Player.Position = at;
                    if (!behind && Vec3.DistanceXZ(at, start) < 4f) break;
                    Step(g, .1);
                    empty.Player.Position += new Vec3(0f, 60f, 0f);
                    Step(empty, .1);
                    least = Math.Min(least, car.Aside - alone.Aside);
                    driven += car.Speed * .1f;
                    behindBy = Math.Max(behindBy, Vec3.DistanceXZ(car.Vehicle.Position, alone.Vehicle.Position));
                }
                TestContext.WriteLine($"{(behind ? "followed" : "met")}: {half:0.00} m aside, {driven:0} m driven, at most {-least:0.00} m nearer to the middle and {behindBy:0.00} m behind");
                Assert.Greater(driven, 15f);
                Assert.Less(behindBy, .05f, "It drives as if it were alone");
            }
        }

        [Test]
        public void NobodyIsEverSuddenlySomewhereElseInTheRoad()
        {
            GameSession g = Above();
            var last = new Dictionary<StreetTraffic.Car, (float Aside, float Yaw, float Way, bool Hand)>();
            float worst = 0f, turn = 0f, letGo = 0f;
            int steered = 0;
            VehicleState parked = null;
            var rng = DeterministicRandom.Derive(5, "test");
            for (int i = 0; i < 6000; i++)
            {
                // Now and then somebody parks before a car and drives off again, the infected come and go, and the survivor moves on.
                if (i % 200 == 40 && Near(g, 150f).FirstOrDefault(c => c.Right > 1f) is StreetTraffic.Car before)
                    parked = Put(g, before.Vehicle.Position + before.Forward * 24f + RightOf(before) * 1.6f, before.Forward);
                if (i % 200 == 140 && parked != null) g.World.Vehicles.Remove(parked.Id);
                if (i % 300 == 118) g.Zombies.Spawn(g.World.Layout.Ground(Town.X + rng.Range(-60f, 60f), Town.Z), "wanderer", rng);
                if (i % 300 == 268) g.World.Zombies.Clear();
                if (i % 30 == 0) g.Player.Position = new Vec3(Town.X + (i / 30 % 4 - 1.5f) * 34f, g.Player.Position.Y, Town.Z);
                Step(g, .05);
                if (i % 5 == 0) g.Traffic.Panic(.25);
                foreach (StreetTraffic.Car car in Near(g))
                {
                    Vec3 f = car.Forward;
                    float yaw = car.Vehicle.Yaw, way = (float)(Math.Atan2(f.X, f.Z) * 180 / Math.PI);
                    if (last.TryGetValue(car, out var was))
                    {
                        worst = Math.Max(worst, Math.Abs(car.Aside - was.Aside));
                        float off = (yaw - way) - (was.Yaw - was.Way);
                        off = Math.Abs(off - (float)Math.Round(off / 360f) * 360f);
                        turn = Math.Max(turn, off);
                        if (was.Hand && car.Nerve == null) letGo = Math.Max(letGo, off);
                    }
                    last[car] = (car.Aside, yaw, way, car.Nerve != null);
                    if (car.Nerve != null) steered++;
                }
                foreach (StreetTraffic.Car gone in last.Keys.Where(c => !Near(g).Contains(c)).ToArray()) last.Remove(gone);
            }
            TestContext.WriteLine($"at most {worst * 100f:0.0} cm aside and {turn:0.0} degrees of the nose in a twentieth of a second, {letGo:0.0} where a driver lets go of the wheel; {steered} times by hand");
            Assert.Greater(steered, 50, "Something did happen");
            Assert.Less(worst, 1.8f * .05f + .04f);
            Assert.Less(turn, 9f, "The nose comes round within a sixth of a second");
            Assert.Less(letGo, 1.5f);
        }

        [Test]
        public void TheInfectedSomewhereInTheStreets_DoNotSendTheCarsBackOverTheLine()
        {
            GameSession g = Above();
            float Median(bool danger)
            {
                var aside = new List<float>();
                for (int i = 0; i < 2400; i++)
                {
                    if (danger && g.World.Zombies.Count == 0) g.Zombies.Spawn(g.World.Layout.Ground(Town.X, Town.Z + 180f), "wanderer", DeterministicRandom.Derive(1, "test"));
                    Step(g, .25);
                    g.Traffic.Panic(.25);
                    foreach (StreetTraffic.Car car in Near(g, 150f))
                        if (car.Right > .8f) aside.Add(car.Aside - car.Right);
                }
                Assert.Greater(aside.Count, 100);
                aside.Sort();
                return aside[aside.Count / 20];
            }
            float calm = Median(false), wary = Median(true);
            TestContext.WriteLine($"19 of 20 no further left of their own half than {-calm:0.00} m, with the infected about {-wary:0.00} m");
            Assert.Greater(wary, -.3f);
        }

        [Test]
        public void ADriverWhoStoodBeforeSomebody_GetsRoundThem()
        {
            GameSession g = Above();
            StreetTraffic.Car car = OnItsHalf(g);
            // Dead ahead of where it drives now, not of its round, and standing there.
            Vec3 at = car.Vehicle.Position + car.Forward * 22f;
            ZombieState z = g.Zombies.Spawn(at, "wanderer", DeterministicRandom.Derive(1, "test"));
            float from = car.Metres, past = 0f;
            for (int i = 0; i < 900 && past < 45f; i++)
            {
                z.Position = at;
                Step(g, .05);
                past = (car.Metres - from + car.Route.Length) % car.Route.Length;
                Vec3 to = z.Position - car.Vehicle.Position;
                float ahead = to.X * car.Forward.X + to.Z * car.Forward.Z, beside = Math.Abs(to.X * car.Forward.Z - to.Z * car.Forward.X);
                Assert.IsFalse(Math.Abs(ahead) < car.HalfLength && beside < car.HalfWidth - .1f, "not over them");
            }
            Assert.GreaterOrEqual(past, 45f, "The car has come past");
        }

        [Test]
        public void InTheTown_NoTwoCarsMeetInOneStreet_AndNoneIsStuck()
        {
            GameSession g = Above();
            var moved = new Dictionary<StreetTraffic.Car, (float At, double Since)>();
            float nearest = float.MaxValue;
            for (int i = 0; i < 4 * 3600; i++)
            {
                Step(g, .25);
                StreetTraffic.Car[] near = Near(g).ToArray();
                for (int a = 0; a < near.Length; a++)
                {
                    StreetTraffic.Car car = near[a];
                    if (!moved.TryGetValue(car, out var last) || Math.Abs(car.Metres - last.At) > 2f) moved[car] = (car.Metres, g.Now);
                    else Assert.Less(g.Now - last.Since, 200, $"{car.Vehicle.SeedKey} stands at {car.Vehicle.Position}");
                    for (int b = 0; b < a; b++)
                        nearest = Math.Min(nearest, Vec3.DistanceXZ(car.Vehicle.Position, near[b].Vehicle.Position) - car.HalfLength - near[b].HalfLength);
                }
            }
            TestContext.WriteLine($"{moved.Count} cars, never nearer than {nearest:0.0} m from bumper to bumper in an hour");
            Assert.Greater(moved.Count, 10);
            Assert.Greater(nearest, 1f);
        }

        [Test]
        public void ALoadedGame_DrivesOnTheSameHalf()
        {
            GameSession g = Above();
            // Some of them calm, some in the middle of steering round somebody.
            StreetTraffic.Car car = OnItsHalf(g);
            Put(g, car.Vehicle.Position + car.Forward * 24f + RightOf(car) * 1.6f, car.Forward);
            for (int i = 0; i < 8; i++) Step(g, .05);
            Assert.IsTrue(g.World.Outbreak.Drivers.Count > 0, "He is on his way over");
            GameSession copy = OutbreakTests.Reload(g);
            for (int i = 0; i < 400; i++)
            {
                foreach (StreetTraffic.Car mine in Near(g))
                {
                    StreetTraffic.Car same = copy.Traffic.NearbyCars.First(c => c.Vehicle.SeedKey == mine.Vehicle.SeedKey);
                    Assert.Less(Vec3.Distance(mine.Vehicle.Position, same.Vehicle.Position), .002f, $"{mine.Vehicle.SeedKey} after {i} steps");
                }
                Step(g, .05);
                Step(copy, .05);
            }
        }
    }
}
