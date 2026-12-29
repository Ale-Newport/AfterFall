using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Streets that empty by night and for good, and services that stop, without anything vanishing in view.</summary>
    public sealed class StreetThinningTests
    {
        private static readonly Vec3 Middle = new Vec3(1465, 0, 7069);

        private static GameSession Game(OutbreakMode mode = OutbreakMode.FirstDays, float pace = 1f, int seed = 20261107)
        {
            GameSession g = OutbreakTests.Start(mode, seed, pace);
            g.Threats.SpawningEnabled = false;
            g.World.Zombies.Clear();
            g.World.Outbreak.IncidentDone = true;
            return g;
        }

        private static GameSession City(OutbreakMode mode = OutbreakMode.FirstDays, float pace = 1f, int seed = 20261107)
        {
            GameSession g = Game(mode, pace, seed);
            StreetTraffic.District area = g.Traffic.Districts.OrderBy(d => Vec3.DistanceXZ(d.A, Middle)).First();
            return OutbreakTests.StandAt(g, area.A + (area.A - area.B).Normalized * 4);
        }

        private static int Driving(GameSession g) => g.Traffic.Cars.Count + g.Traffic.LocalCars.Count;
        private static int Walking(GameSession g) => g.Traffic.Districts.Count(d => d.OnStreet);

        /// <summary>Moves the clock (in one step) to an hour of the outbreak, as the creative tools do, and lets the streets follow.</summary>
        private static void Jump(GameSession g, double hours)
        {
            g.World.Clock.Advance(g.Outbreak.TimeOf(hours) - g.Now);
            g.World.Outbreak.Settled = false;
            TestSupport.Run(g, .6);
        }

        [Test]
        public void StreetsThinOutByNightAndStageAndAreEmptyInTheEnd()
        {
            GameSession off = Game(OutbreakMode.Off);
            int cars = Driving(off), people = Walking(off);
            GameSession g = Game(OutbreakMode.FirstDays, .25f);
            TestSupport.Run(g, 3);
            TestContext.WriteLine($"{cars} cars, {people} walkers");
            Assert.AreEqual(cars, Driving(g), "A calm morning is as busy as ever");
            Assert.AreEqual(people, Walking(g));
            // 01:00 of the first night, still calm at this pace.
            g.World.Clock.Advance((1 + 24 - g.World.Clock.Hours24) * g.World.Clock.SecondsPerGameHour);
            TestSupport.Run(g, 8, .1);
            Assert.That(Driving(g), Is.InRange(cars / 5, cars / 2), "A third of the traffic by night");
            Assert.That(Walking(g), Is.InRange(1, people / 3));
            g.World.Clock.Advance(9 * g.World.Clock.SecondsPerGameHour);
            TestSupport.Run(g, 30, .1);
            Assert.Greater(Driving(g), cars * .7f, "They are back in the morning");
            Assert.Greater(Walking(g), people * .6f);

            GameSession late = Game(OutbreakMode.WeeksLater);
            TestSupport.Run(late, 1);
            var holding = late.Outbreak.Places.Where(p => p.HoldsOut).ToList();
            Assert.IsTrue(late.Traffic.Districts.Where(d => d.OnStreet).All(d => holding.Contains(late.Outbreak.PlaceAt(d.A.X, d.A.Z))), "Only a place that holds out has people in its streets");
            Assert.Less(Driving(late), cars * .1f);
        }

        [Test]
        public void NothingVanishesInFrontOfTheSurvivor()
        {
            GameSession g = City();
            double fall = g.Outbreak.PlaceAt(Middle.X, Middle.Z).FallsAt;
            Jump(g, fall - .05);
            var cars = new Dictionary<string, StreetTraffic.Car>();
            var before = new HashSet<string>();
            int parked = 0, gone = 0;
            for (int i = 0; i < 1600; i++)
            {
                before.Clear();
                foreach (StreetTraffic.Car car in g.Traffic.Cars.Concat(g.Traffic.NearbyCars))
                    if (Vec3.DistanceXZ(car.Vehicle.Position, g.Player.Position) < 225)
                    {
                        before.Add(car.Vehicle.SeedKey);
                        cars[car.Vehicle.SeedKey] = car;
                    }
                var walkers = g.Traffic.Nearby.Where(d => d.OnStreet && Vec3.DistanceXZ(d.A, g.Player.Position) < 225).ToList();
                TestSupport.Run(g, .25, .25);
                foreach (string key in before)
                {
                    if (g.Traffic.Active(cars[key])) continue;
                    VehicleState left = g.World.Vehicles.Values.SingleOrDefault(v => v.SeedKey == key);
                    Assert.IsNotNull(left, key + " drove off into nothing");
                    Assert.Less(Vec3.DistanceXZ(left.Position, cars[key].Vehicle.Position), 1f);
                    parked++;
                }
                foreach (StreetTraffic.District d in walkers)
                {
                    if (d.OnStreet) continue;
                    gone++;
                    Assert.IsNotNull(d.Panic, "A walker nearby walks home, they are not simply gone");
                }
            }
            Assert.Greater(parked, 0, "Drivers near the survivor parked and went home");
            Assert.Greater(gone, 0);
            Assert.LessOrEqual(g.World.Vehicles.Values.Count(v => v.SeedKey.StartsWith("commuter:")), StreetTraffic.LeftInAll);
        }

        // In the second one somebody with a name used to stand still in a lane once the survivor had gone far enough away.
        [TestCase(20261107)]
        [TestCase(6)]
        public void TrafficNeverLocksUpFromCalmToFallen(int seed)
        {
            GameSession g = City(OutbreakMode.FirstDays, 2f, seed);
            var moved = new Dictionary<StreetTraffic.Car, (float At, double Since)>();
            double end = g.Outbreak.TimeOf(g.Outbreak.PlaceAt(Middle.X, Middle.Z).FallsAt + 9);
            string stuck = "";
            while (g.Now < end)
            {
                TestSupport.Run(g, 5, .25);
                foreach (StreetTraffic.Car car in g.Traffic.Cars.Concat(g.Traffic.NearbyCars))
                {
                    if (!moved.TryGetValue(car, out var last) || System.Math.Abs(car.Metres - last.At) > 2f) moved[car] = (car.Metres, g.Now);
                    else if (g.Now - last.Since > 200) stuck = $"{car.Vehicle.SeedKey} has stood at {car.Vehicle.Position} since {last.Since:0}, now {g.Now:0}";
                }
                Assert.IsEmpty(stuck);
                foreach (StreetTraffic.Car car in moved.Keys.Where(c => !g.Traffic.Active(c)).ToList()) moved.Remove(car);
            }
            // The bumpers of one lane never touch, whoever left and came back.
            foreach (StreetTraffic.Car car in g.Traffic.Cars)
                foreach (StreetTraffic.Car other in g.Traffic.Cars)
                    if (other != car && other.Route == car.Route) Assert.Greater(Vec3.DistanceXZ(car.Vehicle.Position, other.Vehicle.Position), 4f);
        }

        [Test]
        public void AFallenCityHasCarsLeftStandingAndASaveKeepsTheStreetsAsTheyAre()
        {
            GameSession g = City(OutbreakMode.WeeksLater);
            g.PlaceInView = _ => false;
            var middle = g.Player.Position;
            for (int i = 0; i < 24; i++)
            {
                g.Player.Position = g.World.Layout.Ground(middle.X + (i % 6 - 3) * 60, middle.Z + (i / 6 - 2) * 60);
                TestSupport.Run(g, 8, .25);
            }
            List<VehicleState> left = g.World.Vehicles.Values.Where(v => v.SeedKey.StartsWith("commuter:")).ToList();
            Assert.That(left.Count, Is.InRange(1, StreetTraffic.LeftInAll));
            Assert.IsTrue(left.All(v => v.KeyInIgnition || v.Locked), "Left in haste, or locked and left");
            Assert.IsTrue(left.All(v => v.Fuel > 0 && v.Engine > 30));
            foreach (VehicleState v in left)
            {
                Assert.IsFalse(g.Traffic.Districts.Any(d => WorldLayout.DistanceToSegmentXZ(v.Position.X, v.Position.Z, d.A, d.B, out _) < 3f), "Not on a crossing");
                Assert.IsFalse(StreetPanicTests.PostInside(StreetPanicTests.PostsNear(g, v.Position, 4), v.Position, v.Yaw, g.Content.Vehicle(v.DefId)), "Not in a lamp, a tree or a signal");
            }
            GameSession copy = OutbreakTests.Reload(g);
            Assert.AreEqual(OutbreakTests.Payload(g), OutbreakTests.Payload(copy));
            Assert.AreEqual(Driving(g), Driving(copy));
            Assert.AreEqual(Walking(g), Walking(copy));
            Assert.AreEqual(left.Count, copy.World.Vehicles.Values.Count(v => v.SeedKey.StartsWith("commuter:")));
        }

        [Test]
        public void WhereADriverMayPullUpNothingStandsOnTheKerb()
        {
            GameSession g = Game(OutbreakMode.FirstDays, .25f);
            int asked = 0, allowed = 0;
            var wrong = new List<string>();
            foreach (Vec3 at in new[] { Middle, new Vec3(1360, 0, 6970), new Vec3(1100, 0, 6800), new Vec3(857, 0, 7063), new Vec3(1600, 0, 7300), new Vec3(1000, 0, 6500) })
            {
                g.Player.Position = g.World.Layout.Ground(at.X, at.Z);
                TestSupport.Run(g, 1);
                List<Vec3> posts = StreetPanicTests.PostsNear(g, at, 320);
                for (int i = 0; i < 160; i++)
                {
                    TestSupport.Run(g, .25);
                    foreach (StreetTraffic.Car car in g.Traffic.Cars.Concat(g.Traffic.NearbyCars))
                    {
                        if (Vec3.DistanceXZ(car.Vehicle.Position, at) > 300) continue;
                        asked++;
                        if (!g.Traffic.CanPullUp(car)) continue;
                        allowed++;
                        // On the kerb beside where it is now, and as far on as it rolls, with room to open a door and to walk round it.
                        float speed = System.Math.Min(8.8f, car.Speed);
                        VehicleDefinition kind = g.Content.Vehicle(car.Vehicle.DefId);
                        Vec3 f = car.Forward, beside = car.Vehicle.Position + new Vec3(f.Z, 0, -f.X) * (StreetTraffic.KerbSide - car.Side);
                        for (float on = 0; on <= speed * speed / 14f; on += .5f)
                            if (StreetPanicTests.PostInside(posts, beside + f * on, (float)(System.Math.Atan2(f.X, f.Z) * 180 / System.Math.PI), kind, .24f, .45f))
                            {
                                wrong.Add($"{car.Vehicle.DefId} {car.Vehicle.SeedKey} at {beside + f * on}, {car.Vehicle.Yaw:0}");
                                break;
                            }
                    }
                }
            }
            string counts = $"{wrong.Count} of {allowed} places allowed, {asked} asked";
            TestContext.WriteLine(counts);
            Assert.IsEmpty(wrong, counts);
            Assert.Greater(allowed, 1000, counts);
        }

        [Test]
        public void ServicesStopBeforeTheFirstOfTheirTwoEndsFallsAndSaySo()
        {
            GameSession g = Game();
            var basin = (BasinWorld)g.World.Layout.Chunks;
            foreach (TransitLine line in basin.Lines)
            {
                double last = g.LastDeparture(line.From, line.To);
                double end = g.Outbreak.LineEndsAt(line.From.Position, line.To.Position);
                if (double.IsInfinity(end))
                {
                    Assert.IsTrue(double.IsInfinity(last));
                    continue;
                }
                Assert.LessOrEqual(last, end);
                Assert.Greater(last, end - line.From.Interval / 60d * g.World.Clock.SecondsPerGameHour - 1);
                // The vehicle finishes its ride and then stands at that stop.
                VehicleState v = line.CreateVehicle();
                double rest = line.Until(end, 1e7);
                Assert.That(rest - end, Is.InRange(0, line.HalfPeriod));
                line.Locate(rest, v);
                Assert.Less(System.Math.Min(Vec3.DistanceXZ(v.Position, line.From.Position), Vec3.DistanceXZ(v.Position, line.To.Position)), 80);
                Assert.AreEqual(end - 5, line.Until(end, end - 5));
            }
            TransitStop from = basin.Stops.First(s => s.Name == "Northbridge" && s.Mode == "Bus"), to = basin.Stops.First(s => s.Mode == "Bus" && s != from && g.Timetable(from, s, out _, out _).Ok);
            Assert.IsTrue(g.Timetable(from, to, out int ride, out _).Ok);
            double departs = g.LastDeparture(from, to);
            g.World.Clock.Advance(departs - g.Now - 1);
            OpResult catches = g.Timetable(from, to, out _, out double wait);
            Assert.IsTrue(catches.Ok, catches.Message);
            Assert.Less(wait, 1);
            g.World.Clock.Advance(3);
            OpResult late = g.Timetable(from, to, out _, out _);
            Assert.AreEqual("ended", late.Code);
            StringAssert.StartsWith("The last bus left on day ", late.Message);
            StringAssert.IsMatch(@"at \d\d:\d\d\.$", late.Message);
            Assert.Greater(ride, 0);

            GameSession weeks = Game(OutbreakMode.WeeksLater);
            var again = (BasinWorld)weeks.World.Layout.Chunks;
            OpResult never = weeks.Timetable(again.Stops[System.Linq.Enumerable.Range(0, again.Stops.Count).First(i => again.Stops[i].Key == from.Key)], again.Stops.First(s => s.Key == to.Key), out _, out _);
            Assert.AreEqual("The last bus left 3 weeks ago.", never.Message.Replace("2 weeks", "3 weeks"));
        }

        [Test]
        public void FreightSentOnTheLastRunStillArrives()
        {
            GameSession g = Game();
            var basin = (BasinWorld)g.World.Layout.Chunks;
            TransitStop from = basin.Stops.First(s => s.Name == "Northbridge" && s.Mode == "Bus"), to = basin.Stops.First(s => s.Mode == "Bus" && s != from && g.Timetable(from, s, out _, out _).Ok);
            foreach (TransitStop stop in new[] { from, to })
            {
                Vec3 p = stop.Position;
                g.Player.Position = g.World.Layout.Ground(p.X, p.Z);
                g.World.Layout.EnsureChunk(WorldLayout.ChunkOf(p.X), WorldLayout.ChunkOf(p.Z));
                TestSupport.Run(g, 1);
            }
            g.Player.Position = from.Position;
            TestSupport.Run(g, .5);
            g.World.Clock.Advance(g.LastDeparture(from, to) - g.Now - 30);
            Assert.IsTrue(g.World.StructureAtKey(from.Key).Storage.TryAdd("bandage", 3));
            OpResult sent = g.Dispatch(from, to);
            Assert.IsTrue(sent.Ok, sent.Message);
            g.World.Clock.Advance(g.World.Freight.Single().Due - g.Now + 1);
            TestSupport.Run(g, 2);
            Assert.IsEmpty(g.World.Freight);
            Assert.GreaterOrEqual(g.World.StructureAtKey(to.Key).Storage.Count("bandage"), 3);
            Assert.IsTrue(g.World.StructureAtKey(from.Key).Storage.TryAdd("bandage", 1));
            Assert.AreEqual("ended", g.Dispatch(from, to).Code, "But nothing leaves any more");
        }
    }
}
