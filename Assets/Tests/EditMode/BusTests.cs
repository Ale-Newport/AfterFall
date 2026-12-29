using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The service buses: in their lane by the clock, at the kerb of their stops, and among cars, people and infected.</summary>
    public sealed class BusTests
    {
        private const float HalfWidth = 1.13f, HalfLength = 3.65f;

        private static GameSession City() => OutbreakTests.Start(OutbreakMode.Off, 20261107);

        private static TransitLine[] Buses(GameSession g) => ((BasinWorld)g.World.Layout.Chunks).Lines.Where(l => l.IsBus).ToArray();

        private static Vec3 RightOf(BusPose p) => new Vec3(p.Ahead.Z, 0f, -p.Ahead.X);

        /// <summary>Metres from the middle of the road to the middle of the bus, to the right as it drives.</summary>
        private static float Beside(TransitLine line, BusPose p)
        {
            float best = float.MaxValue, side = 0f;
            for (int i = 1; i < line.Way.Count; i++)
            {
                Vec3 a = line.Way[i - 1], b = line.Way[i];
                float d = WorldLayout.DistanceToSegmentXZ(p.At.X, p.At.Z, a, b, out float t);
                if (d >= best) continue;
                best = d;
                Vec3 on = Vec3.Lerp(a, b, t), along = (b - a).Normalized;
                float right = (p.At.X - on.X) * along.Z - (p.At.Z - on.Z) * along.X;
                side = along.X * p.Ahead.X + along.Z * p.Ahead.Z >= 0f ? right : -right;
            }
            return side;
        }

        private static void Run(GameSession g, double seconds, double dt, Func<bool> step)
        {
            for (double t = 0; t < seconds; t += dt)
            {
                g.World.Clock.Advance(dt);
                g.Traffic.Step(dt);
                if (step()) return;
            }
        }

        [Test]
        public void ABus_KeepsToTheRight_BothWays()
        {
            foreach (TransitLine line in Buses(City()))
                foreach (int way in new[] { 0, 1 })
                {
                    int all = 0, left = 0;
                    double sum = 0;
                    for (double t = 0; t < line.HalfPeriod; t += .5)
                    {
                        BusPose p = line.Pose(way * line.HalfPeriod + t - line.Phase);
                        if (p.AtStop || p.Turning) continue;
                        float side = Beside(line, p);
                        all++;
                        sum += side;
                        if (side < .3f) left++;
                    }
                    string say = $"{line.Key}, way {way}: {sum / all:0.00} m right of the middle, {left} of {all} left of it";
                    TestContext.WriteLine(say);
                    Assert.Greater(all, 100, say);
                    Assert.That(sum / all, Is.InRange(.7, 2.4), say);
                    // Only where a corner is cut short, and coming out of a turn.
                    Assert.Less(left, all * .06, say);
                }
        }

        [Test]
        public void ItsWay_HasNoJumps_AndComesRoundAgain()
        {
            foreach (TransitLine line in Buses(City()))
            {
                double round = 2 * line.HalfPeriod;
                BusPose last = line.Pose(-line.Phase);
                for (double t = .05; t <= round; t += .05)
                {
                    BusPose p = line.Pose(t - line.Phase);
                    float moved = Vec3.DistanceXZ(p.At, last.At), turned = Math.Abs((p.Yaw - last.Yaw) % 360f);
                    if (turned > 180f) turned = 360f - turned;
                    Assert.Less(moved, .46f, $"{line.Key} at {t:0.00} of its round");
                    Assert.Less(turned, 6f, $"{line.Key} at {t:0.00} of its round");
                    // Forwards or backwards along its own axis: it only slips sideways as it swings round a corner.
                    if (moved > .1f)
                    {
                        Vec3 way = (p.At - last.At) * (1f / moved);
                        float slip = Math.Abs(way.X * RightOf(p).X + way.Z * RightOf(p).Z);
                        Assert.Less(slip, .5f + .35f * turned, $"{line.Key} slides at {t:0.00}");
                        if (slip < .4f) Assert.Greater((way.X * p.Ahead.X + way.Z * p.Ahead.Z) * p.Speed, -.2f, $"{line.Key} at {t:0.00}");
                    }
                    last = p;
                }
                BusPose a = line.Pose(1000), b = line.Pose(1000 + round);
                Assert.Less(Vec3.DistanceXZ(a.At, b.At), .01f, line.Key);
            }
        }

        [Test]
        public void ItStands_AtTheKerbOfItsStop_AndNotInTheWayOfThoseWhoWait()
        {
            foreach (TransitLine line in Buses(City()))
                for (int end = 0; end < 2; end++)
                {
                    TransitStop stop = end == 0 ? line.From : line.To;
                    BusPose p = line.Pose(end * line.HalfPeriod + 4 - line.Phase);
                    string say = $"{line.Key} at {stop.Name}";
                    Assert.IsTrue(p.AtStop && p.Braking && p.Speed == 0f && !p.Turning, say);
                    Assert.AreEqual(p.At, line.Pose(end * line.HalfPeriod + 7 - line.Phase).At, say);
                    Assert.Less(Vec3.DistanceXZ(p.At, stop.Position), 45f, say);
                    Assert.Greater(Beside(line, p), .4f, say);
                    // Its door is on the side of the stop, and whoever waits there does not stand under it: the approach is on the road.
                    Vec3 door = p.At + p.Ahead * 1.25f + RightOf(p) * HalfWidth, across = p.At + p.Ahead * 1.25f - RightOf(p) * HalfWidth;
                    if (Vec3.DistanceXZ(p.At, stop.Position) < 30f) Assert.Less(Vec3.DistanceXZ(door, stop.Position), Vec3.DistanceXZ(across, stop.Position) + .5f, say);
                    Assert.IsFalse(FleetRules.Touch(p.At, p.Yaw, HalfWidth, HalfLength, stop.Arrival, 0f, .4f, .4f), say);
                }
        }

        [Test]
        public void ItWaits_WithItsFootOnTheBrake_AndIsOnTheRoadSoonAfter()
        {
            foreach (TransitLine line in Buses(City()))
                for (int end = 0; end < 2; end++)
                {
                    double due = end * line.HalfPeriod - line.Phase, leaves = 8;
                    string say = $"{line.Key} from {(end == 0 ? line.From : line.To).Name}";
                    for (double t = 0; t < 8; t += .25)
                    {
                        BusPose p = line.Pose(due + t);
                        Assert.IsTrue(p.AtStop && p.Braking && !p.Turning, $"{say}, {t:0.00} s after it was due");
                    }
                    bool Drives(double t)
                    {
                        BusPose p = line.Pose(due + t);
                        return !p.AtStop && !p.Turning && p.Speed > 7f;
                    }
                    while (leaves < 200 && !Drives(leaves)) leaves += .25;
                    // A turn takes a quarter of a minute, a red light behind it the better part of one.
                    Assert.Less(leaves, 100, say + ": seconds until it drives along its road");
                    // The tour films the turn of this one right behind its stop, at the hour of its other pictures.
                    if (end == 0 && line.From.Name == "Northbridge") Assert.IsTrue(line.Pose(due + 10).Turning, say + " turns round as it leaves");
                }
        }

        [Test]
        public void NoTwoBuses_AreEverInOnePlace()
        {
            TransitLine[] buses = Buses(City());
            // Everything repeats after this: rounds of 480, 960, 1440 and 1920 seconds.
            const int round = 5760;
            foreach (TransitLine line in buses) Assert.AreEqual(0, round % (2 * line.HalfPeriod), line.Key);
            var bad = new List<string>();
            for (int i = 0; i < buses.Length; i++)
                for (int j = 0; j < i; j++)
                    for (double t = 0; t < round; t += .5)
                    {
                        BusPose a = buses[i].Pose(t), b = buses[j].Pose(t);
                        if (Vec3.DistanceXZ(a.At, b.At) > 8f || !FleetRules.Touch(a.At, a.Yaw, HalfWidth, HalfLength, b.At, b.Yaw, HalfWidth, HalfLength)) continue;
                        // Past one that stands at its stop it swings out (StreetTraffic.Buses): the plan alone does not know that.
                        if (a.AtStop != b.AtStop && !a.Turning && !b.Turning) continue;
                        bad.Add($"{buses[i].Key} and {buses[j].Key} at {t:0.0}");
                        break;
                    }
            Assert.IsEmpty(bad);
        }

        [Test]
        public void ItStops_AtARedLight()
        {
            // The bus crosses the lines of the lit crossings; the cars tell where those are and what they show.
            GameSession g = City();
            int passed = 0, red = 0;
            foreach (TransitLine line in Buses(g))
            {
                double start = 2 * line.HalfPeriod - line.Phase;
                BusPose last = line.Pose(start);
                for (double t = .25; t < 2 * line.HalfPeriod; t += .25)
                {
                    double now = start + t;
                    BusPose p = line.Pose(now);
                    Vec3 nose = p.At + p.Ahead * HalfLength, was = last.At + last.Ahead * HalfLength;
                    foreach (StreetTraffic.District area in g.Traffic.Districts)
                    {
                        if (!area.Lit || p.Turning || Math.Abs(nose.X - area.A.X) > 40f || Math.Abs(nose.Z - area.A.Z) > 40f) continue;
                        foreach (StreetTraffic.Signal head in area.Heads)
                        {
                            double yaw = (head.Heading + 180) * Math.PI / 180;
                            var into = new Vec3((float)Math.Sin(yaw), 0f, (float)Math.Cos(yaw));
                            if (into.X * p.Ahead.X + into.Z * p.Ahead.Z < .8f) continue;
                            float before = (was.X - head.Bar.X) * into.X + (was.Z - head.Bar.Z) * into.Z, after = (nose.X - head.Bar.X) * into.X + (nose.Z - head.Bar.Z) * into.Z;
                            float aside = Math.Abs((nose.X - head.Bar.X) * into.Z - (nose.Z - head.Bar.Z) * into.X);
                            if (before > .3f || after <= .3f || aside > 4.5f) continue;
                            passed++;
                            // Amber finds it too near to stop now and then.
                            if (area.Light(head, now) == NorthbridgeJunction.Light.Red) red++;
                        }
                    }
                    last = p;
                }
            }
            TestContext.WriteLine($"{passed} lights passed, {red} of them red");
            Assert.Greater(passed, 60);
            Assert.LessOrEqual(red, passed / 20);
        }

        [Test]
        public void CarsAndBuses_KeepApart()
        {
            GameSession g = City();
            var basin = (BasinWorld)g.World.Layout.Chunks;
            var bad = new List<string>();
            double together = 0;
            foreach (string name in new[] { "Northbridge", "Kesselmouth", "Harrowgate", "Stonebridge", "Gullhaven", "Greater Millbrook" })
            {
                TransitStop stop = basin.Stops.First(s => s.Mode == "Bus" && s.Name == name);
                g.Player.Position = g.World.Layout.Ground(stop.Position.X, stop.Position.Z) + new Vec3(0f, 40f, 0f);
                var on = new HashSet<string>();
                double arrived = g.Now;
                Run(g, 480, .1, () =>
                {
                    // Whoever is brought here in an instant finds the cars as nobody has minded them.
                    if (g.Now - arrived < 10) return false;
                    foreach (StreetTraffic.Bus bus in g.Traffic.Buses)
                    {
                        if (!bus.Near || Vec3.DistanceXZ(bus.Pose.At, stop.Position) > 200f) continue;
                        foreach (StreetTraffic.Car car in g.Traffic.NearbyCars.Concat(g.Traffic.Cars))
                        {
                            if (Vec3.DistanceXZ(car.Vehicle.Position, bus.Pose.At) > 9f) continue;
                            together += .1;
                            if (FleetRules.Touch(bus.Pose.At, bus.Pose.Yaw, HalfWidth, HalfLength, car.Vehicle.Position, car.Vehicle.Yaw, car.HalfWidth, car.HalfLength) &&
                                on.Add(bus.Line.Key + car.Vehicle.SeedKey)) bad.Add($"{name}: {bus.Line.Key} and {car.Vehicle.SeedKey} at {bus.Pose.At}, {bus.Pose.Speed:0.0} and {car.Speed:0.0} m/s");
                        }
                    }
                    return false;
                });
            }
            TestContext.WriteLine($"{together:0} s side by side, {bad.Count} met: " + string.Join("; ", bad));
            Assert.Greater(together, 20, "buses and cars have met on the road at all");
            Assert.LessOrEqual(bad.Count, 0);
        }

        [Test]
        public void AsItIsShown_ItGlidesAside_AndNoTwoMeet()
        {
            GameSession g = City();
            var basin = (BasinWorld)g.World.Layout.Chunks;
            float widest = 0f;
            foreach (string name in new[] { "Dunmere", "Kesselmouth", "Saltcombe" })
            {
                TransitStop stop = basin.Stops.First(s => s.Mode == "Bus" && s.Name == name);
                g.Player.Position = g.World.Layout.Ground(stop.Position.X, stop.Position.Z) + new Vec3(0f, 40f, 0f);
                var before = new Dictionary<string, BusPose>();
                double arrived = g.Now;
                Run(g, 720, .1, () =>
                {
                    StreetTraffic.Bus[] near = g.Traffic.Buses.Where(b => b.Near).ToArray();
                    foreach (StreetTraffic.Bus bus in near)
                    {
                        string say = $"{bus.Line.Key} near {name} at {g.Now - arrived:0.0}";
                        BusPose p = bus.Pose, plan = bus.Line.Pose(g.Now);
                        Assert.LessOrEqual(Vec3.DistanceXZ(p.At, plan.At), StreetTraffic.SwingLeft + .01f, say);
                        widest = Math.Max(widest, Math.Abs(bus.Swing));
                        if (before.TryGetValue(bus.Line.Key, out BusPose last) && g.Now - arrived > 1)
                        {
                            // As fast as it drives (at most 8.4 m/s) and 2 m/s aside.
                            Assert.Less(Vec3.DistanceXZ(p.At, last.At), .9f, say);
                            float turned = Math.Abs((p.Yaw - last.Yaw) % 360f);
                            Assert.Less(Math.Min(turned, 360f - turned), 9f, say);
                            // It does not slide where it stands.
                            if (plan.Speed == 0f && Math.Abs(last.Speed) < .01f) Assert.Less(Vec3.DistanceXZ(p.At, last.At), .05f, say);
                        }
                        before[bus.Line.Key] = p;
                        foreach (StreetTraffic.Bus other in near)
                            if (other != bus && Vec3.DistanceXZ(other.Pose.At, p.At) < 8f)
                                Assert.IsFalse(FleetRules.Touch(p.At, p.Yaw, HalfWidth, HalfLength, other.Pose.At, other.Pose.Yaw, HalfWidth, HalfLength), $"{say}: against {other.Line.Key}");
                    }
                    return false;
                });
            }
            Assert.Greater(widest, .8f, "it has made room for something at all");
        }

        [Test]
        public void InTheMiddleOfASwing_ASaveKeepsIt()
        {
            GameSession g = City();
            TransitStop stop = ((BasinWorld)g.World.Layout.Chunks).Stops.First(s => s.Mode == "Bus" && s.Name == "Dunmere");
            g.Player.Position = g.World.Layout.Ground(stop.Position.X, stop.Position.Z) + new Vec3(0f, 40f, 0f);
            StreetTraffic.Bus swings = null;
            Run(g, 900, .1, () => (swings = g.Traffic.Buses.FirstOrDefault(b => b.Near && b.Swing < -.3f && b.Pose.Speed > 2f)) != null);
            Assert.IsNotNull(swings, "one gives way to something");
            GameSession r = OutbreakTests.Reload(g);
            for (int i = 0; i < 100; i++)
            {
                foreach (GameSession s in new[] { g, r })
                {
                    s.World.Clock.Advance(.1);
                    s.Traffic.Step(.1);
                }
                foreach ((StreetTraffic.Bus a, StreetTraffic.Bus b) in g.Traffic.Buses.Zip(r.Traffic.Buses, (a, b) => (a, b)))
                {
                    Assert.AreEqual(a.Line.Key, b.Line.Key);
                    Assert.AreEqual(a.Near, b.Near, a.Line.Key);
                    if (!a.Near) continue;
                    // The plan is the same to the hair; what it gives way to are cars, who find their places again.
                    BusPose p = a.Line.Pose(g.Now), q = b.Line.Pose(r.Now);
                    Assert.Less(Vec3.DistanceXZ(p.At, q.At), .01f, a.Line.Key);
                    if (i == 0) Assert.Less(Vec3.DistanceXZ(a.Pose.At, b.Pose.At), .05f, a.Line.Key);
                    Assert.Less(Vec3.DistanceXZ(a.Pose.At, b.Pose.At), .6f, $"{a.Line.Key} after {i * .1:0.0} s");
                }
            }
        }

        // A place in the lane where the bus is at speed, some seconds from now.
        private static BusPose OnItsWay(GameSession g, TransitLine line, double ahead)
        {
            double t = g.Now + 1;
            while (true)
            {
                bool clear = true;
                for (double k = 0; k <= ahead + 1; k += .5)
                {
                    BusPose p = line.Pose(t + k);
                    clear &= p.Speed > 7f && !p.Turning;
                }
                if (clear) break;
                t += 1;
            }
            g.World.Clock.Advance(t - g.Now);
            return line.Pose(t + ahead);
        }

        [Test]
        public void WhoeverStandsInItsWay_IsWarned_ThenStruck_AndLives()
        {
            GameSession g = City();
            TransitLine line = Buses(g)[0];
            BusPose there = OnItsWay(g, line, 9);
            g.Player.Position = g.World.Layout.Ground(there.At.X, there.At.Z);
            var said = new List<string>();
            double horn = -1, told = -1, struck = -1;
            using (g.Events.Subscribe<StreetSound>(s => horn = s.Clip == StreetSound.Horn && horn < 0 ? g.Now : horn))
            using (g.Events.Subscribe<Notification>(n =>
            {
                said.Add(n.Message);
                if (told < 0 && n.Message.Contains("bus")) told = g.Now;
            }))
            {
                for (int i = 0; i < 160 && struck < 0; i++)
                {
                    g.Update(.1);
                    g.Player.Position = g.World.Layout.Ground(there.At.X, there.At.Z);
                    if (!g.Traffic.BusAgainst(g.Player.Position, .34f, out StreetTraffic.Bus bus, out Vec3 aside, out float closing)) continue;
                    Assert.AreEqual(line.Key, bus.Line.Key);
                    Assert.Greater(aside.Magnitude, 0f);
                    if (g.StruckByBus(bus, closing)) struck = g.Now;
                }
            }
            Assert.Greater(struck, 0, "it came");
            Assert.Greater(horn, 0, "the horn");
            Assert.That(struck - horn, Is.GreaterThan(2.5), "seconds of warning by the horn");
            Assert.That(struck - told, Is.GreaterThan(2.5), "and in words: " + string.Join("; ", said));
            Assert.IsFalse(g.Player.Vitals.IsDead);
            Assert.That(g.Player.Vitals.Health, Is.InRange(20f, 60f));
        }

        // The survivor at the wheel of a sedan.
        private static VehicleState Drives(GameSession g, Vec3 at, float yaw)
        {
            VehicleDefinition def = g.Content.Vehicles["sedan"];
            VehicleState car = VehicleService.Create(g.World, g.Content, def, g.World.Layout.Ground(at.X, at.Z), yaw);
            car.Body = 100f;
            g.World.AddVehicle(car);
            g.Player.Position = car.Position;
            g.Player.VehicleId = car.Id;
            return car;
        }

        [Test]
        public void AVehicleInItsLane_IsWarned_AndTakesTheBlow()
        {
            GameSession g = City();
            TransitLine line = Buses(g)[0];
            BusPose there = OnItsWay(g, line, 9);
            VehicleState car = Drives(g, there.At, there.Yaw);
            float body = car.Body;
            double warned = -1, rammed = -1;
            int horns = 0;
            using (g.Events.Subscribe<StreetSound>(s => horns += s.Clip == StreetSound.Horn && warned > 0 ? 1 : 0))
                for (int i = 0; i < 160 && rammed < 0; i++)
                {
                    g.Update(.1);
                    if (warned < 0 && g.Traffic.BusComing < float.PositiveInfinity) warned = g.Now - .1;
                    if (g.BusRam > 0f) rammed = g.Now;
                }
            Assert.Greater(rammed, 0, "it came");
            Assert.That(rammed - warned, Is.InRange(2, 6), "seconds of warning");
            Assert.Greater(horns, 0, "the horn");
            Assert.Less(car.Body, body - 5f);
            Assert.Less(Vec3.DistanceXZ(g.BusRamAt, car.Position), 3f, "where they met");
            Assert.IsFalse(g.Player.Vitals.IsDead);
        }

        [Test]
        public void WhoeverDrivesBeforeIt_IsNotTold()
        {
            GameSession g = City();
            TransitLine line = Buses(g)[0];
            OnItsWay(g, line, 9);
            const double before = 2.6;
            VehicleState car = Drives(g, line.Pose(g.Now + before).At, line.Pose(g.Now + before).Yaw);
            int told = 0;
            using (g.Events.Subscribe<Notification>(n => told += n.Message.Contains("bus is coming") ? 1 : 0))
                for (int i = 0; i < 60; i++)
                {
                    BusPose p = line.Pose(g.Now + .1 + before);
                    car.Position = g.Player.Position = g.World.Layout.Ground(p.At.X, p.At.Z);
                    car.Yaw = p.Yaw;
                    g.Update(.1);
                    // The first moment it does not know yet how fast they go.
                    if (i > 15) Assert.IsTrue(float.IsPositiveInfinity(g.Traffic.BusComing), $"after {i * .1:0.0} s");
                }
            Assert.LessOrEqual(told, 1);
        }

        [Test]
        public void BesideItNobodyIsHurt()
        {
            GameSession g = City();
            TransitLine line = Buses(g)[0];
            BusPose there = OnItsWay(g, line, 4);
            Vec3 pavement = there.At + RightOf(there) * (HalfWidth + .9f);
            g.Player.Position = g.World.Layout.Ground(pavement.X, pavement.Z);
            for (int i = 0; i < 100; i++)
            {
                g.Update(.1);
                g.Player.Position = g.World.Layout.Ground(pavement.X, pavement.Z);
                if (g.Traffic.BusAgainst(g.Player.Position, .34f, out StreetTraffic.Bus bus, out _, out float closing)) Assert.IsFalse(g.StruckByBus(bus, closing));
            }
        }

        [Test]
        public void TheInfected_AreRunDown()
        {
            GameSession g = City();
            TransitLine line = Buses(g)[0];
            BusPose there = OnItsWay(g, line, 3);
            Vec3 away = there.At + RightOf(there) * 30f;
            g.Player.Position = g.World.Layout.Ground(away.X, away.Z);
            g.Threats.SpawningEnabled = false;
            ZombieState z = g.Zombies.Spawn(g.World.Layout.Ground(there.At.X, there.At.Z), "wanderer", new DeterministicRandom(5));
            float health = z.Health;
            bool blow = false;
            for (int i = 0; i < 60 && !blow; i++)
            {
                z.Position = g.World.Layout.Ground(there.At.X, there.At.Z);
                g.Update(.1);
                blow = g.BusBlows.Any(b => b.Who == z.Id && !b.Person);
            }
            Assert.IsTrue(blow);
            Assert.Less(z.Health, health);
            Assert.IsTrue(z.IsDown || z.IsDead);
        }
    }
}
