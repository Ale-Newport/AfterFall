using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Crossings of the coast without traffic lights: nobody waits there for a light that does not stand.</summary>
    public sealed class StreetTurnTests
    {
        /// <summary>How far before the line the middle of a vehicle may be when it has stopped: the line is set for a sedan's, and a longer one stands further back.</summary>
        internal static float AtTheLine(VehicleDefinition kind) => .13f + System.Math.Max(0f, kind.SizeZ * .5f - 2.25f);

        private static WorldState World(double hour)
        {
            WorldLayout coast = WorldGenerator.Generate(20261107, 3, 3, coast: true, northbridge: true, hillside: true);
            var clock = new SimulationClock(2880);
            clock.Advance(hour * clock.SecondsPerGameHour);
            return new WorldState(20261107, new GameSettings(), clock, new IdAllocator(), coast.Size) { Layout = coast, Player = new PlayerState() };
        }

        /// <summary>The crossing whose line a car went over in the last step, or null, and how far from the line it was before.</summary>
        private static StreetTraffic.District Entered(StreetTraffic traffic, StreetTraffic.Car car, float was, out float gap)
        {
            float length = car.Route.Length, driven = (car.Metres - was + length) % length;
            foreach (StreetTraffic.Stop mark in car.Stops)
            {
                gap = (mark.Metres - was + length) % length;
                if (driven > .001f && gap < driven) return traffic.Districts[mark.Head.Group];
            }
            gap = 0f;
            return null;
        }

        [Test]
        public void WhereNoLightStandsNobodyWaitsLongerThanATurn()
        {
            WorldState w = World(2);
            var traffic = new StreetTraffic(w);
            var since = new Dictionary<StreetTraffic.Car, double>();
            var before = new Dictionary<StreetTraffic.Car, float>();
            var waits = new List<(double Seconds, string Where)>();
            int passes = 0;
            foreach (Vec3 at in new[] { new Vec3(936, 0, 3638), new Vec3(1003, 0, 3625), new Vec3(2049, 0, 2930), new Vec3(1386, 0, 2317) })
            {
                w.Player.Position = w.Layout.Ground(at.X, at.Z) + new Vec3(0, 100, 0);
                since.Clear();
                before.Clear();
                for (int tick = 0; tick < 2400; tick++)
                {
                    w.Clock.Advance(.1);
                    traffic.Step(.1);
                    foreach (StreetTraffic.Car car in traffic.NearbyCars)
                    {
                        if (before.TryGetValue(car, out float was) && Entered(traffic, car, was, out float gap) is StreetTraffic.District area && !area.Lit)
                        {
                            Assert.Less(gap, AtTheLine(TestSupport.Content.Vehicle(car.Vehicle.DefId)), $"{area.Key}: everybody stops first");
                            Assert.IsFalse(area.Walking, $"{area.Key}: nobody drives on while somebody crosses");
                            passes++;
                        }
                        before[car] = car.Metres;
                        // At the line of a crossing without lights, with nobody on it.
                        StreetTraffic.District here = car.Speed > .05f ? null : car.Stops.Where(m => (m.Metres - car.Metres + car.Route.Length) % car.Route.Length < .15f + AtTheLine(TestSupport.Content.Vehicle(car.Vehicle.DefId)))
                            .Select(m => traffic.Districts[m.Head.Group]).FirstOrDefault(d => !d.Lit);
                        if (here != null && !here.Walking)
                        {
                            if (!since.ContainsKey(car)) since[car] = w.Clock.ElapsedSeconds;
                        }
                        else if (since.Remove(car, out double from)) waits.Add((w.Clock.ElapsedSeconds - from, $"{car.Vehicle.SeedKey} at {car.Vehicle.Position}"));
                    }
                }
            }
            (double seconds, string where) = waits.OrderByDescending(x => x.Seconds).First();
            string counts = $"{passes} cars drove on, {waits.Count} waits with nobody on the crossing, {waits.Average(x => x.Seconds):0.0} s on average, longest {seconds:0.0} s";
            TestContext.WriteLine(counts);
            Assert.Greater(passes, 40, counts);
            Assert.Less(seconds, 2 * StreetTraffic.TurnSeconds + .5, $"{where}; {counts}");
        }

        [Test]
        public void NobodyPullsOutInFrontOfTheSurvivorsCarWhereNoLightStands()
        {
            WorldState w = World(2);
            var traffic = new StreetTraffic(w);
            var before = new Dictionary<StreetTraffic.Car, float>();
            int walking = Pulled(false), driven = Pulled(true);
            TestContext.WriteLine($"{walking} cars drove on ahead of somebody on foot, {driven} ahead of a car");
            Assert.Greater(walking, 5, "There is traffic at these crossings");
            Assert.AreEqual(0, driven);

            int Pulled(bool driving)
            {
                int pulled = 0;
                w.Player.VehicleId = driving ? new EntityId(77) : EntityId.None;
                foreach (StreetTraffic.District area in traffic.Districts.Where(d => !d.Lit && d.Approaches.Any(a => a.Lined)).Take(24))
                {
                    // Along the main road, from 110 m away to the crossing at 14 m/s, again and again.
                    Vec3 node = area.Nodes[0], way = (area.Approaches.First(a => a.Lined).Bar - node).Normalized;
                    for (int run = 0; run < 8; run++)
                    {
                        before.Clear();
                        for (float away = 110; away > 8; away -= 1.4f)
                        {
                            w.Player.Position = w.Layout.Ground(node.X + way.X * away, node.Z + way.Z * away) + new Vec3(0, 30, 0);
                            w.Clock.Advance(.1);
                            traffic.Step(.1);
                            foreach (StreetTraffic.Car car in traffic.NearbyCars)
                            {
                                if (away < 80 && before.TryGetValue(car, out float was) && Entered(traffic, car, was, out _) == area) pulled++;
                                before[car] = car.Metres;
                            }
                        }
                    }
                }
                return pulled;
            }
        }
    }
}
