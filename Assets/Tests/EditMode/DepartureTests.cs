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
