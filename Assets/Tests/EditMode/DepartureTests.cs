using System;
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
    /// <summary>The last picture of a run that ended well: where the bus may drive, and how the picture runs.</summary>
    public sealed class DepartureTests
    {
        private static readonly string[] Posts = { "Northbridge", "Gullhaven", "Greater Millbrook" };

        private static GameSession At(string name, out EvacuationPost post, int seed = 20261107)
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.FirstDays, seed);
            g.Threats.SpawningEnabled = false;
            post = g.EvacuationPosts.Single(p => p.Name == name);
            g.Player.Position = g.World.Layout.Ground(post.At.X, post.At.Z);
            // Everything within sight of the post stands.
            for (int z = WorldLayout.ChunkOf(post.At.Z - 220f); z <= WorldLayout.ChunkOf(post.At.Z + 220f); z++)
                for (int x = WorldLayout.ChunkOf(post.At.X - 220f); x <= WorldLayout.ChunkOf(post.At.X + 220f); x++)
                    g.World.Layout.EnsureChunk(x, z);
            g.Streaming.Warm(g.Player.Position);
            return g;
        }

        private static List<DepartureWay> Ways(GameSession g, EvacuationPost post) => DepartureWay.Find(g.World, g.Streets, g.Traffic, post.At);

        private static bool OnARoad(WorldLayout layout, Vec3 p, float spare) =>
            Enumerable.Range(0, layout.FixedRoadCount).Select(i => layout.Roads[i]).Any(r => r.Paved && !r.Rail && !r.FootOnly &&
                WorldLayout.DistanceToSegmentXZ(p.X, p.Z, r.Points[0], r.Points[r.Points.Count - 1], out _) < r.Width * .5f - spare);

        [Test]
        public void TheBusFindsAFreeStreetAtEveryPost()
        {
            foreach (int seed in new[] { 20261107, 5 })
                foreach (string name in Posts)
                {
                    GameSession g = At(name, out EvacuationPost post, seed);
                    List<DepartureWay> ways = Ways(g, post);
                    Assert.GreaterOrEqual(ways.Count, 3, name);
                    Vec3 favorite = ways[0].At(0f, out _, out _);
                    Assert.GreaterOrEqual(ways.Count(w => Vec3.DistanceXZ(w.At(0f, out _, out _), favorite) > DepartureWay.Apart), 3, name + ": where one street is closed there are others");
                    Assert.IsTrue(ways.Any(w => w.Length >= 28f), name + ": " + string.Join(", ", ways.Select(w => w.Length)));
                    foreach (DepartureWay way in ways)
                    {
                        Assert.GreaterOrEqual(way.Length, DepartureWay.Shortest);
                        Vec3 last = way.At(0f, out float yaw, out _);
                        Assert.Less(Vec3.DistanceXZ(last, post.At), DepartureWay.Reach + 1f);
                        for (float m = 0f; m <= way.Length; m += .5f)
                        {
                            Vec3 at = way.At(m, out float now, out float slope);
                            string where = $"{name}, {m} m along {ways.IndexOf(way)} at {at}";
                            Assert.IsTrue(OnARoad(g.World.Layout, at, .9f), where + " leaves the street");
                            // All four corners, and never through a wall.
                            foreach (float x in new[] { -DepartureWay.HalfWidth, DepartureWay.HalfWidth })
                                foreach (float z in new[] { -DepartureWay.HalfLength, 0f, DepartureWay.HalfLength })
                                    Assert.IsFalse(g.Streets.Inside(at + WorldGenerator.Rotate(new Vec3(x, 0f, z), now)), where + " goes through a house");
                            Assert.Less(Vec3.DistanceXZ(last, at), .8f, where + " jumps");
                            Assert.Less(Math.Abs(Turn(yaw, now)), 12f, where + " snaps round");
                            Assert.Less(Math.Abs(slope), .25f, where);
                            last = at;
                            yaw = now;
                        }
                    }
                }
        }

        private static float Turn(float a, float b) => ((b - a) % 360f + 540f) % 360f - 180f;

        [Test]
        public void ItDrivesOnTheRight()
        {
            GameSession g = At("Northbridge", out EvacuationPost post);
            foreach (DepartureWay way in Ways(g, post))
            {
                Vec3 bus = way.At(way.Length * .6f, out float yaw, out _), middle = way.Beside(way.Length * .6f, 0f);
                Vec3 off = WorldGenerator.Rotate(bus - middle, -yaw);
                Assert.Greater(off.X, 1f);
                Vec3 beside = WorldGenerator.Rotate(way.Beside(way.Length * .6f, 5f) - middle, -yaw);
                Assert.AreEqual(5f, beside.X, .3f, "To the right of the street as the bus sees it");
            }
        }

        [Test]
        public void ItNeverDrivesOverWhatStandsInTheStreet()
        {
            GameSession g = At("Gullhaven", out EvacuationPost post);
            DepartureWay free = Ways(g, post)[0];
            Vec3 at = free.At(free.Length * .5f, out float yaw, out _);
            // Somebody has parked in the middle of it.
            var car = new VehicleState { Id = g.World.Ids.Allocate(), DefId = "sedan", Position = at, Yaw = yaw + 20f };
            g.World.Vehicles[car.Id] = car;
            (float width, float length) = g.Traffic.HalfSizeOf(car);
            List<DepartureWay> ways = Ways(g, post);
            Assert.IsNotEmpty(ways, "There are other streets, and other directions");
            foreach (DepartureWay way in ways)
                for (float m = 0f; m <= way.Length; m += .5f)
                {
                    Vec3 bus = way.At(m, out float now, out _);
                    foreach (float z in new[] { -1f, 0f, 1f })
                    {
                        Vec3 off = WorldGenerator.Rotate(car.Position + WorldGenerator.Rotate(new Vec3(0f, 0f, z * length), car.Yaw) - bus, -now);
                        Assert.IsFalse(Math.Abs(off.X) < DepartureWay.HalfWidth + width && Math.Abs(off.Z) < DepartureWay.HalfLength, $"{m} m on it touches the car");
                    }
                }
        }

        [Test]
        public void WhereEveryStreetIsBlockedThereIsNoWay()
        {
            GameSession g = At("Gullhaven", out EvacuationPost post);
            // A car across the street every few metres.
            for (int i = 0; i < g.World.Layout.FixedRoadCount; i++)
            {
                RoadPath r = g.World.Layout.Roads[i];
                Vec3 a = r.Points[0], b = r.Points[1];
                if (WorldLayout.DistanceToSegmentXZ(post.At.X, post.At.Z, a, b, out _) > 260f) continue;
                float far = Vec3.DistanceXZ(a, b);
                for (float m = 0f; m <= far; m += 9f)
                    for (float side = -r.Width * .5f; side <= r.Width * .5f; side += 2f)
                    {
                        Vec3 way = (b - a).Normalized, at = Vec3.Lerp(a, b, m / far) + new Vec3(way.Z, 0f, -way.X) * side;
                        if (Vec3.DistanceXZ(at, post.At) > 230f) continue;
                        var v = new VehicleState { Id = g.World.Ids.Allocate(), DefId = "sedan", Position = at };
                        g.World.Vehicles[v.Id] = v;
                    }
            }
            Assert.IsEmpty(Ways(g, post));
        }

        [Test]
        public void ItBrakesForWhoeverWalksIntoItsWay()
        {
            GameSession g = At("Northbridge", out EvacuationPost post);
            DepartureWay way = Ways(g, post)[0];
            var moving = new StreetThings();
            Vec3 start = way.At(0f, out _, out _), walker = way.At(14f, out _, out _);
            moving.Clear(start, 60f);
            Assert.IsFalse(way.Taken(moving));
            Assert.AreEqual(18f, way.Gap(0f, moving));
            moving.Add(walker, .5f);
            Assert.Less(way.Gap(0f, moving), 14f - DepartureWay.HalfLength);
            var run = Ready(way.Length);
            Vec3 bus = start;
            while (run.Now != DepartureRun.Part.Over)
            {
                run.Step(1f / 30f, way.Gap(run.Metres, moving));
                bus = way.At(run.Metres, out _, out _);
                Assert.Greater(Vec3.DistanceXZ(bus, walker), DepartureWay.HalfLength + .5f, "It stops before them");
            }
            Assert.Greater(Vec3.DistanceXZ(bus, start), 2f, "It had pulled out");
            moving.Clear(start, 60f);
            moving.Add(start, .5f);
            Assert.IsTrue(way.Taken(moving), "Nobody is run over where it appears");
        }

        /// <summary>The buses of the city's lines keep to their timetable and stop for nobody: it leaves where none of them comes by.</summary>
        [Test]
        public void ItLeavesWhereNoBusOfTheCityComesBy()
        {
            int met = 0, free = 0;
            foreach (string name in Posts)
            {
                GameSession g = At(name, out EvacuationPost post);
                var basin = (BasinWorld)g.World.Layout.Chunks;
                List<DepartureWay> ways = Ways(g, post);
                List<TransitLine> lines = basin.Lines.Where(l => l.From.Mode == "Bus").ToList();
                var coming = new StreetThings();
                var there = new StreetThings();
                VehicleState bus = lines[0].CreateVehicle();
                for (int at = 0; at < 480; at += 6, g.World.Clock.Advance(6))
                {
                    coming.Clear(post.At, DepartureWay.Reach + DepartureWay.Longest);
                    coming.Timetable(g.World, g.Outbreak, DepartureRun.LongestSeconds);
                    foreach (DepartureWay way in ways)
                    {
                        if (way.Crosses(coming))
                        {
                            met++;
                            continue;
                        }
                        free++;
                        if (coming.Count == 0) continue;
                        DepartureRun run = Ready(way.Length);
                        while (run.Now != DepartureRun.Part.Over)
                        {
                            run.Step(.1f, 100f);
                            Vec3 me = way.At(run.Metres, out float yaw, out _);
                            Assert.LessOrEqual(run.Metres, DepartureWay.SeenWay, "What is looked at is as far as it comes");
                            there.Clear(me, 20f);
                            foreach (TransitLine line in lines)
                            {
                                line.Locate(line.Until(g.Outbreak.LineEndsAt(line.From.Position, line.To.Position), g.Now + run.Elapsed - DepartureRun.DipSeconds), bus);
                                there.AddCar(bus.Position, bus.Yaw, DepartureWay.HalfWidth, DepartureWay.HalfLength);
                            }
                            for (float z = -2.5f; z <= 2.5f; z += .5f)
                                Assert.IsFalse(there.Near(me + WorldGenerator.Rotate(new Vec3(0f, 0f, z), yaw), DepartureWay.HalfWidth - .15f), $"{name} at {at} s: a bus drives into it {run.Metres:0.0} m on its way");
                        }
                    }
                }
            }
            Assert.Greater(met, 0, "They do come by");
            Assert.Greater(free, met * 3, "But seldom");
        }

        [Test]
        public void AStreetOnWhichNothingMovesComesFirst()
        {
            GameSession g = At("Gullhaven", out EvacuationPost post);
            List<DepartureWay> ways = Ways(g, post);
            var moving = new StreetThings();
            var coming = new StreetThings();
            void Empty()
            {
                moving.Clear(post.At, 400f);
                coming.Clear(post.At, 400f);
            }
            Empty();
            CollectionAssert.AreEqual(ways, DepartureWay.Open(ways, moving, coming, out int quiet), "With empty streets the best stays the best");
            Assert.AreEqual(ways.Count, quiet);

            // A car waits farther on in the best street: it is taken only if there is no other.
            moving.Add(ways[0].At(20f, out _, out _), 1f);
            List<DepartureWay> open = DepartureWay.Open(ways, moving, coming, out quiet);
            Assert.That(quiet, Is.InRange(1, open.Count - 1));
            Assert.GreaterOrEqual(open.IndexOf(ways[0]), quiet, "It is not ruled out");
            Assert.IsTrue(open.Take(quiet).All(w => !w.Crosses(moving)) && open.Skip(quiet).All(w => w.Crosses(moving)));
            CollectionAssert.AreEqual(ways.Where(w => !w.Crosses(moving) && !w.Taken(moving)), open.Take(quiet), "in the order they had");

            // Somebody where it would stand, or a bus of the city to come: not at all.
            Empty();
            moving.Add(ways[0].At(0f, out _, out _), .5f);
            Assert.IsFalse(DepartureWay.Open(ways, moving, coming, out _).Contains(ways[0]));
            Empty();
            coming.Add(ways[0].At(20f, out _, out _), 1f);
            Assert.IsFalse(DepartureWay.Open(ways, moving, coming, out _).Contains(ways[0]));
        }

        [Test]
        public void WhoeverIsOnACrossingCountsForAllOfTheWayTheyStillHave()
        {
            GameSession g = At("Gullhaven", out EvacuationPost post);
            StreetTraffic.District area = null;
            for (int i = 0; i < 400 && area == null; i++)
            {
                TestSupport.Run(g, .25);
                area = g.Traffic.Nearby.FirstOrDefault(a => a.Walking && a.Shown && a.Panic == null && (a.Returning ? a.Progress > .7f : a.Progress < .3f));
            }
            Assert.IsNotNull(area, "Somebody crosses");
            var things = new StreetThings();
            things.Clear(area.A, 60f);
            things.Walkers(g.Traffic);
            Vec3 from = area.Returning ? area.B : area.A, to = area.Returning ? area.A : area.B;
            Assert.IsTrue(things.Near(Vec3.Lerp(from, to, .6f), .4f) && things.Near(Vec3.Lerp(from, to, .9f), .4f), "They will be there");
        }

        /// <summary>It has no light of its own at the crossings: those at the kerb let it go by, and those already in the street are waited for.</summary>
        [Test]
        public void NobodySetsOffAcrossTheStreetBeforeIt()
        {
            GameSession g = At("Gullhaven", out EvacuationPost post);
            bool Waits(StreetTraffic.District a) => a.HasPedestrian && a.Shown && a.Panic == null && !a.Walking;
            StreetTraffic.District area = null;
            // One who does cross within a turn of the lights if nothing comes.
            var crossed = new HashSet<StreetTraffic.District>();
            for (int i = 0; i < 240; i++)
            {
                TestSupport.Run(g, .25);
                foreach (StreetTraffic.District a in g.Traffic.Nearby)
                    if (a.Walking && a.Panic == null) crossed.Add(a);
            }
            for (int i = 0; i < 240 && area == null; i++)
            {
                area = g.Traffic.Nearby.FirstOrDefault(a => crossed.Contains(a) && Waits(a) && Vec3.DistanceXZ(a.A, g.Player.Position) < 250f);
                if (area == null) TestSupport.Run(g, .25);
            }
            Assert.IsNotNull(area);
            Vec3 over = (area.B - area.A).Normalized, along = new Vec3(over.Z, 0f, -over.X);
            // Twenty metres before the crossing, on its way over it.
            g.Traffic.Guest = new VehicleState { DefId = "service_bus", Position = Vec3.Lerp(area.A, area.B, .5f) - along * 20f, Yaw = (float)(Math.Atan2(along.X, along.Z) * 180 / Math.PI) };
            for (int i = 0; i < 480; i++)
            {
                TestSupport.Run(g, .25);
                Assert.IsFalse(area.Walking, $"Sets off before the bus after {i * .25f} s");
            }
            // It has gone by.
            g.Traffic.Guest.Position += along * 40f;
            bool walks = false;
            for (int i = 0; i < 480 && !walks; i++)
            {
                TestSupport.Run(g, .25);
                walks = area.Walking;
            }
            Assert.IsTrue(walks, "and crosses behind it");
        }

        /// <summary>The whole of it, again and again from morning on in a town full of traffic: the bus gets away.</summary>
        [Test]
        public void ItIsSeenToDriveOff_WheneverItLeaves()
        {
            GameSession g = At("Gullhaven", out EvacuationPost post);
            SimulationClock clock = g.World.Clock;
            clock.Advance((6.8 / 24.0 - clock.TimeOfDay01 + 1.0) % 1.0 * clock.DayLengthSeconds);
            TestSupport.Run(g, 5);
            List<TransitLine> lines = ((BasinWorld)g.World.Layout.Chunks).Lines.Where(l => l.From.Mode == "Bus").ToList();
            List<VehicleState> buses = lines.Select(l => l.CreateVehicle()).ToList();
            void Services()
            {
                for (int i = 0; i < lines.Count; i++) lines[i].Locate(lines[i].Until(g.Outbreak.LineEndsAt(lines[i].From.Position, lines[i].To.Position), g.Now), buses[i]);
            }
            var moving = new StreetThings();
            var coming = new StreetThings();
            var held = new List<string>();
            var approaching = new StreetThings();
            int alternatives = 0;
            const int starts = 60;
            for (int start = 0; start < starts; start++)
            {
                TestSupport.Run(g, 7);
                Services();
                moving.Watch(g.World, g.Traffic, buses, post.At, DepartureWay.Reach + DepartureWay.Longest);
                moving.Walkers(g.Traffic);
                coming.Clear(post.At, DepartureWay.Reach + DepartureWay.Longest);
                coming.Timetable(g.World, g.Outbreak, DepartureRun.LongestSeconds);
                approaching.Clear(post.At, DepartureWay.Reach + DepartureWay.Longest);
                approaching.Approaches(g.Traffic, DepartureRun.LongestSeconds);
                List<DepartureWay> ways = Ways(g, post);
                List<DepartureWay> open = DepartureWay.Open(ways, moving, coming, out int quiet, approaching);
                List<DepartureWay> before = DepartureWay.Open(ways, moving, coming, out _);
                CollectionAssert.AreEquivalent(before, open, "A forecast alone cannot rule out a street");
                DepartureWay way = open.FirstOrDefault();
                if (quiet > 0 && before[0].Crosses(approaching))
                {
                    alternatives++;
                    Assert.IsFalse(way.Crosses(approaching), "Leave on the clear street while another car approaches");
                }
                Assert.IsNotNull(way, $"{clock.FormatTime()}: no way");
                DepartureRun run = Ready(way.Length);
                var bus = new VehicleState { DefId = "service_bus" };
                g.Traffic.Guest = bus;
                while (run.Now != DepartureRun.Part.Over)
                {
                    bus.Position = way.At(run.Metres, out float yaw, out _);
                    bus.Yaw = yaw;
                    TestSupport.Run(g, .05);
                    Services();
                    moving.Watch(g.World, g.Traffic, buses, bus.Position, 45f);
                    run.Step(.05f, way.Gap(run.Metres, moving));
                }
                g.Traffic.Guest = null;
                if (run.Metres <= Math.Min(17f, way.Length * .6f)) held.Add($"{clock.FormatTime()}: {run.Metres:0.0} m");
            }
            Assert.Greater(alternatives, 0, "A car approaches a crossing on the preferred street");
            Assert.LessOrEqual(held.Count, 1, "Held up: " + string.Join(", ", held));
        }

        /// <summary>Whether a car goes straight on along its lane for thirty metres.</summary>
        private static bool Straight(StreetTraffic.Car car)
        {
            Vec3 on = car.Vehicle.Position + car.Forward * 30f;
            for (float t = 0f; t < car.Route.Period; t += .02f)
                if (Vec3.DistanceXZ(car.Route.Sample(t, out Vec3 way, out _), on) < .5f && way.X * car.Forward.X + way.Z * car.Forward.Z > .99f) return true;
            return false;
        }

        [Test]
        public void TheOthersWaitForItLikeForAParkedCar()
        {
            GameSession g = At("Northbridge", out EvacuationPost post);
            // A car on a free street, and the bus twenty-four metres before it on the same lane.
            StreetTraffic.Car car = null;
            for (int i = 0; i < 400 && car == null; i++)
            {
                TestSupport.Run(g, .25);
                car = g.Traffic.Cars.Concat(g.Traffic.NearbyCars).FirstOrDefault(c => c.OnDuty && c.CanPullOver(4f) && c.Speed > 5f && Vec3.DistanceXZ(c.Vehicle.Position, g.Player.Position) < 200f && Straight(c) &&
                    !g.Traffic.Cars.Concat(g.Traffic.NearbyCars).Any(o => o != c && Vec3.DistanceXZ(o.Vehicle.Position, c.Vehicle.Position) < 25f));
            }
            Assert.IsNotNull(car, "A car drives by");
            Vec3 before = car.Vehicle.Position, way = car.Forward, bus = before + way * 24f;
            g.Traffic.Guest = new VehicleState { DefId = "service_bus", Position = bus, Yaw = (float)(Math.Atan2(way.X, way.Z) * 180 / Math.PI) };
            for (int i = 0; i < 80; i++)
            {
                TestSupport.Run(g, .1);
                Vec3 apart = WorldGenerator.Rotate(car.Vehicle.Position - bus, -g.Traffic.Guest.Yaw);
                Assert.IsFalse(Math.Abs(apart.X) < DepartureWay.HalfWidth + car.HalfWidth && Math.Abs(apart.Z) < DepartureWay.HalfLength + car.HalfLength,
                    $"It drives into the bus after {i * .1f:0.0} s: {apart} from it at {car.Speed} m/s");
            }
            Assert.Less(car.Speed, 1f, $"It waits, {WorldGenerator.Rotate(car.Vehicle.Position - bus, -g.Traffic.Guest.Yaw)} from it");
            Assert.IsFalse(g.World.Vehicles.Values.Contains(g.Traffic.Guest), "It belongs to nobody's game");
            g.Traffic.Guest = null;
            for (int i = 0; i < 90 && Vec3.DistanceXZ(car.Vehicle.Position, before) < 30f; i++) TestSupport.Run(g, 1);
            Assert.GreaterOrEqual(Vec3.DistanceXZ(car.Vehicle.Position, before), 30f, "And drives on when it has gone");
        }

        // ------------------------------------------------------------------ the course of the picture

        private static DepartureRun Ready(float length)
        {
            var run = new DepartureRun();
            while (run.Now == DepartureRun.Part.Dip) run.Step(1f / 60f, 100f);
            run.Ready(length);
            return run;
        }

        [Test]
        public void ThePictureTakesSixToNineSecondsAndEndsInTheDark([Values(16f, 22f, 30f, 60f)] float length, [Values(15, 60, 144)] int frames)
        {
            var run = Ready(length);
            float black = 0f;
            bool seen = false;
            while (run.Now != DepartureRun.Part.Over)
            {
                float before = run.Black;
                run.Step(1f / frames, 100f);
                Assert.That(run.Black, Is.InRange(0f, 1f));
                Assert.That(run.Sound, Is.InRange(0f, 1f));
                if (run.Now == DepartureRun.Part.Aboard) Assert.AreEqual(1f, run.Black, "Nobody sees them vanish");
                if (run.Now == DepartureRun.Part.Street) Assert.LessOrEqual(Math.Abs(run.Black - before), 2.2f / frames / DepartureRun.RiseSeconds + 1e-3f, "It never cuts");
                if (run.Black < .01f) seen = true;
                black = run.Black;
                Assert.LessOrEqual(run.Metres, length);
                Assert.LessOrEqual(run.Speed, DepartureRun.Fastest);
                Assert.Less(run.Elapsed, 20f);
            }
            Assert.IsTrue(seen);
            Assert.AreEqual(1f, black);
            Assert.AreEqual(0f, run.Sound);
            Assert.That(run.Elapsed, Is.InRange(6f, 9.2f));
            Assert.Greater(run.Metres, 9f, "It has driven off");
        }

        [Test]
        public void AKeyEndsItSoon_ButNotTheClickThatLeftTheTable()
        {
            var run = new DepartureRun();
            run.Step(.1f, 100f);
            Assert.IsFalse(run.Skip());
            foreach (float at in new[] { .45f, 1f, 3f, 7.5f })
            {
                run = new DepartureRun();
                while (run.Elapsed < at)
                {
                    run.Step(.02f, 100f);
                    if (run.Now == DepartureRun.Part.Aboard) run.Ready(40f);
                }
                float black = run.Black;
                Assert.IsTrue(run.Skip());
                Assert.IsFalse(run.Skip(), "Once is enough");
                run.Step(.02f, 100f);
                Assert.GreaterOrEqual(run.Black, black - 1e-4f, "It only gets darker");
                float from = run.Elapsed;
                while (run.Now != DepartureRun.Part.Over) run.Step(.02f, 100f);
                Assert.Less(run.Elapsed - from, DepartureRun.CutSeconds + .05f);
                Assert.AreEqual(1f, run.Black);
                Assert.AreEqual(0f, run.Sound);
            }
        }

        [Test]
        public void WithoutAStreetItIsOnlyHeard_AndTheRunStillEnds()
        {
            foreach (bool told in new[] { true, false })
            {
                var run = new DepartureRun();
                while (run.Now != DepartureRun.Part.Over)
                {
                    run.Step(.03f, 100f);
                    if (told && run.Now == DepartureRun.Part.Aboard) run.Unseen();
                    Assert.AreNotEqual(DepartureRun.Part.Street, run.Now);
                    if (run.Elapsed > DepartureRun.DipSeconds + .05f) Assert.AreEqual(1f, run.Black);
                    Assert.Less(run.Elapsed, 6f, "Whatever is missing, the page comes");
                }
                Assert.AreEqual(0f, run.Sound);
            }
            // Held up for good by something that never moves.
            DepartureRun stuck = Ready(40f);
            while (stuck.Now != DepartureRun.Part.Over)
            {
                stuck.Step(.03f, 0f);
                Assert.Less(stuck.Elapsed, 9f);
            }
            Assert.AreEqual(0f, stuck.Metres);
        }
    }
}
