using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    public sealed class CoastTests
    {
        private static GameSession Start(bool metro = false, bool hillside = false, bool furnished = false)
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = furnished ? GameSettings.FurnishedCoastContent : hillside ? GameSettings.HillsideContent : metro ? GameSettings.NorthbridgeContent : GameSettings.CoastContent;
            return NewGameFactory.Create(TestSupport.Content, 20261107, settings);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static System.WeakReference LeaveWorld()
        {
            var layout = WorldGenerator.Generate(20261107, 3, coast: true);
            layout.HeightAt(800, 800);
            return new System.WeakReference(layout.Height);
        }

#if !UNITY_5_3_OR_NEWER
        [Test]
        public void WarmBasinMapSamplesAllocateNoPerPixelState()
        {
            var basin = (BasinWorld)WorldGenerator.Generate(20261107, 3, 3).Chunks;
            float Sample(int x, int z) => basin.MapHeight(x, z) + basin.MapBiome(x, z).City + basin.MapDensity(x, z);
            float total = Sample(40000, 28000);
            long start = System.GC.GetAllocatedBytesForCurrentThread();
            for (int z = 28000; z < 28128; z++)
                for (int x = 40000; x < 40128; x++)
                    total += Sample(x, z);
            long cost = System.GC.GetAllocatedBytesForCurrentThread() - start;
            Assert.Greater(total, 0);
            Assert.Less(cost, 1024, "Map queries allocated inside the sample loop");
        }
#endif

        [Test]
        public void LastSampleDoesNotRootThePreviousWorld()
        {
            var old = LeaveWorld();
            System.GC.Collect();
            System.GC.WaitForPendingFinalizers();
            System.GC.Collect();
            Assert.IsFalse(old.IsAlive);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void ShuttlesVisitEveryStopAndResumeOnTheirOwnNetwork(bool metro, bool hillside)
        {
            var g = Start(metro, hillside);
            var layout = g.World.Layout;
            var basin = (BasinWorld)layout.Chunks;
            g.World.Clock.Advance(1324.75);
            var warnings = new List<string>();
            var loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(g.World, "traffic", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            Assert.AreEqual(metro, loaded.Settings.HasNorthbridge());
            Assert.AreEqual(hillside, loaded.Settings.HasHillside());
            var routes = ((BasinWorld)loaded.Layout.Chunks).Lines;
            Assert.AreEqual(metro ? 23 : 20, basin.Lines.Count);
            Assert.AreEqual(metro ? 23 : 20, routes.Select(l => l.Key).Distinct().Count());
            CollectionAssert.AreEquivalent(basin.Stops, basin.Lines.SelectMany(l => new[] { l.From, l.To }).Distinct());
            foreach (var line in basin.Lines)
            {
                var v = line.CreateVehicle();
                var next = routes.Single(r => r.Key == v.SeedKey);
                var copy = next.CreateVehicle();
                line.Locate(g.Now, v);
                next.Locate(loaded.Clock.ElapsedSeconds, copy);
                Assert.AreEqual(v.Position, copy.Position);
                Assert.AreEqual(v.Yaw, copy.Yaw);
                Assert.AreEqual(line.From.Mode, line.To.Mode);
                double start = line.HalfPeriod * 2 - line.Phase;
                line.Locate(start, v);
                var a = v.Position;
                line.Locate(start + 7, v);
                Assert.AreEqual(a, v.Position);
                line.Locate(start + line.HalfPeriod, v);
                // A bus stands at the kerb, off the crossing that the stop may be at.
                int near = line.From.Mode == "Ferry" ? 55 : line.IsBus ? 45 : 40;
                Assert.Less(Vec3.DistanceXZ(v.Position, line.To.Position), near, line.Key);
                Assert.Less(Vec3.DistanceXZ(a, line.From.Position), near, line.Key);
                Assert.Greater(Vec3.DistanceXZ(v.Position, a), 500);
                line.Locate(start + 2 * line.HalfPeriod, v);
                Assert.AreEqual(a, v.Position);
                Vec3 last = a;
                for (int i = 1; i <= line.HalfPeriod * 2; i++)
                {
                    line.Locate(start + i * .5, v);
                    var p = v.Position;
                    Assert.Less(Vec3.DistanceXZ(p, last), 21, line.Key);
                    Assert.IsTrue(layout.IsInsideMap(p.X, p.Z), line.Key);
                    last = p;
                    if (line.From.Mode == "Ferry")
                    {
                        Assert.IsTrue(layout.CoarseWaterAt(p.X, p.Z, out float level), line.Key);
                        Assert.AreEqual(level, p.Y, .01f);
                    }
                    else if (line.From.Mode == "Air")
                    {
                        Assert.GreaterOrEqual(p.Y + .05f, basin.CoarseHeight(p.X, p.Z), line.Key);
                    }
                    else if (i % 10 == 0)
                    {
                        // A train on the middle of its track, a bus between the kerbs (BusTests: in its lane), or a little over them
                        // where it rounds a sharp corner and while it turns.
                        bool rail = line.From.Mode == "Rail";
                        float over = line.IsBus && line.Pose(start + i * .5).Turning ? 1f : .3f;
                        Assert.IsTrue(layout.Roads.Any(r => r.Rail == rail && !r.FootOnly &&
                            WorldLayout.DistanceToSegmentXZ(p.X, p.Z, r.Points[0], r.Points[1], out _) < (rail ? .01f : r.Width * .5f + over)), line.Key);
                    }
                }
            }
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void TimetableConnectsEveryStopAndRefusesRemoteBoarding(bool metro, bool hillside)
        {
            var g = Start(metro, hillside);
            var w = g.World;
            var coast = (BasinWorld)w.Layout.Chunks;
            Assert.AreEqual(10240, w.Layout.Size);
            Assert.AreEqual(metro ? 27 : 24, coast.Stops.Count);
            Assert.Greater(w.Layout.Lakes.Count, 0);
            foreach (var lake in w.Layout.Lakes) Assert.IsTrue(w.Layout.IsWater(lake.Center.X, lake.Center.Z));
            int routes = 0;
            foreach (var stop in coast.Stops)
            {
                Assert.IsFalse(w.Layout.IsWater(stop.Arrival.X, stop.Arrival.Z), stop.Key);
                Assert.IsTrue(Vec3.DistanceXZ(stop.Arrival, stop.Position) < 3);
                foreach (var next in coast.Stops)
                {
                    bool valid = next != stop && stop.Mode == next.Mode;
                    Assert.AreEqual(valid, g.Timetable(stop, next, out int minutes, out double wait).Ok);
                    if (!valid) continue;
                    routes++;
                    Assert.IsTrue(minutes >= 3 && wait >= 0 && wait < stop.Interval);
                    Assert.AreEqual(coast.ServiceMetres(stop, next), coast.ServiceMetres(next, stop));
                    if (Vec3.DistanceXZ(stop.Position, g.Player.Position) > 4)
                        Assert.IsFalse(g.CheckDeparture(stop, next, out _).Ok);
                }
            }
            Assert.AreEqual(metro ? 330 : 234, routes);
            foreach (var stop in coast.Stops)
            {
                g.Player.Position = stop.Arrival;
                g.Streaming.Warm(stop.Arrival);
                var desk = w.StructureAtKey(stop.Key);
                Assert.IsTrue(desk?.Storage != null && g.CanAccess(desk.Storage.Id, out _), stop.Key);
                foreach (var to in coast.Stops.Where(t => t != stop && t.Mode == stop.Mode))
                {
                    Assert.IsTrue(g.CheckDeparture(stop, to, out double due).Ok, stop.Key);
                    Assert.Greater(due, g.Now);
                }
            }
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void SavedCoastalAddressRetainsItsOwnHouseAndFurnishings(bool metro, bool hillside)
        {
            var g = Start(metro, hillside);
            BuildingPlan House(WorldLayout layout)
            {
                var lot = layout.EnsureChunk(WorldLayout.ChunkOf(952), WorldLayout.ChunkOf(3657)).Blocks
                    .Single(b => System.Math.Round(b.Position.X) == 952 && System.Math.Round(b.Position.Z) == 3657);
                return BuildingPlans.PlaceCityBlock(lot).Plan;
            }
            var plan = House(g.World.Layout);
            StringAssert.EndsWith(hillside ? "|5c" : metro ? "|4c" : "|3c", plan.Id);
            if (metro)
            {
                Assert.IsTrue(plan.Rooms.Any(r => r.Function == "utility" && r.Floor == 1));
                Assert.AreEqual(1, plan.Decor.Count(d => d.Kind == "dining"));
                var couch = plan.Decor.Single(d => d.Kind == "sofa");
                var tv = plan.Decor.Single(d => d.Kind == "tv");
                Assert.AreEqual(180, System.Math.Abs(couch.Yaw - tv.Yaw));
                Assert.Less(System.Math.Abs(couch.X - tv.X) + System.Math.Abs(couch.Z - tv.Z), 5);
            }
            var warnings = new List<string>();
            var loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(g.World, "house", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            var restored = House(loaded.Layout);
            Assert.AreEqual(plan.Id, restored.Id);
            CollectionAssert.AreEqual(plan.Fixtures.Select(f => f.Key), restored.Fixtures.Select(f => f.Key));
            CollectionAssert.AreEqual(plan.Rooms.Select(r => r.Function), restored.Rooms.Select(r => r.Function));
        }

        [Test]
        public void OddOfficeBayKeepsTheSameCorridorOnMonoAndDotNet()
        {
            var tower = BuildingPlans.Get("cb|city_tower|1190_6648|28.8|36.9|18|5|6c");
            var hall = tower.Rooms.Single(r => r.Name == "Floor 1 · corridor");
            Assert.AreEqual(1.8f, (hall.Z0 + hall.Z1) * .5f, .001f);
            Assert.AreEqual(330, tower.Decor.Count(d => d.TryVolume(out _)));
            var seats = tower.Decor.Where(d => (d.Kind == "bench" || d.Kind == "armchair") &&
                tower.RoomAt(d.Floor, d.X, d.Z)?.Name.EndsWith(" · stair hall") == true).ToArray();
            Assert.IsNotEmpty(seats);
            foreach (var seat in seats)
            {
                var lift = tower.Decor.Single(d => d.Floor == seat.Floor && d.Kind == "lift");
                Assert.Greater(seat.Z - lift.Z, 3f);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FurnishingRevisionPreservesAddressesAndRemovedFurniture(bool furnished)
        {
            var game = Start(true, true, furnished);
            var centre = NorthbridgeJunction.Centre;
            var layout = game.World.Layout;
            var blocks = layout.EnsureChunk(WorldLayout.ChunkOf(centre.X), WorldLayout.ChunkOf(centre.Z)).Blocks;
            int extra = 0;
            string removed = null;
            var windows = new List<string>();
            foreach (var block in blocks)
            {
                var plan = BuildingPlans.PlaceCityBlock(block).Plan;
                StringAssert.EndsWith(furnished ? "|6c" : "|5c", plan.Id);
                var basis = BuildingPlans.Get(plan.Id.Replace("|6c", "|5c"));
                Assert.IsEmpty(BuildingPlanValidator.Check(plan));
                Assert.AreEqual(basis.Fixtures.Count, plan.Fixtures.Count);
                bool ShiftedOffice(int f) => plan.Rooms.Any(r => r.Floor == f && r.Function == "office" &&
                    basis.Rooms.Any(old => old.Name == r.Name && old.Z0 != r.Z0));
                for (int i = 0; i < plan.Fixtures.Count; i++)
                {
                    var a = basis.Fixtures[i];
                    var b = plan.Fixtures[i];
                    Assert.AreEqual((a.Key.Substring(basis.Id.Length), a.DefId, a.Floor),
                        (b.Key.Substring(plan.Id.Length), b.DefId, b.Floor));
                    if (!ShiftedOffice(a.Floor))
                        Assert.AreEqual((a.X, a.Z, a.Yaw), (b.X, b.Z, b.Yaw));
                }
                for (int f = 0; f < plan.Floors; f++)
                {
                    var panes = PlanWindows.On(plan, f);
                    if (panes.Length > 0 && block.Kind == "city_tower")
                    {
                        windows.Add(panes[0].Key);
                        game.World.Windows.Add(panes[0].Key, new WindowState { Open = true });
                    }
                    if (ShiftedOffice(f))
                    {
                        Assert.AreEqual("city_tower", block.Kind);
                        Assert.IsTrue(furnished);
                        Assert.AreEqual(PlanWindows.On(basis, f).Length, panes.Length);
                        continue;
                    }
                    CollectionAssert.AreEqual(PlanWindows.On(basis, f).Select(w => (w.Key.Substring(basis.Id.Length), w.X, w.Z)),
                        panes.Select(w => (w.Key.Substring(plan.Id.Length), w.X, w.Z)));
                }
                for (int i = 0; i < basis.Decor.Count; i++)
                {
                    var a = basis.Decor[i];
                    var b = plan.Decor[i];
                    Assert.AreEqual((a.Kind, a.Floor), (b.Kind, b.Floor));
                    if (!ShiftedOffice(a.Floor))
                        Assert.AreEqual((a.Variant, a.X, a.Z, a.Yaw), (b.Variant, b.X, b.Z, b.Yaw));
                }
                extra += plan.Decor.Count - basis.Decor.Count;
                for (int i = furnished ? basis.Decor.Count : 0; i < plan.Decor.Count; i++)
                    if (plan.Decor[i].TryVolume(out _))
                        removed = WorldState.FittingKey(plan.Id, i, plan.Decor[i].Kind);
            }
            Assert.AreEqual(furnished, extra > 0);
            Assert.IsNotNull(removed);
            game.World.RemovedFittings.Add(removed);
            var warnings = new List<string>();
            var saved = SaveSerializer.Serialize(game.World, "furniture", 1);
            var restored = SaveSerializer.Deserialize(saved, TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            Assert.AreEqual(furnished, restored.Settings.HasFurnishedRooms());
            Assert.IsTrue(WorldState.TryFitting(removed, out string address, out int index));
            var house = BuildingPlans.LocateCityBlock(restored.Layout, address);
            Assert.NotNull(house);
            Assert.AreEqual(removed, WorldState.FittingKey(house.Plan.Id, index, house.Plan.Decor[index].Kind));
            CollectionAssert.Contains(restored.RemovedIn(address), index);
            Assert.IsNotEmpty(windows);
            foreach (string key in windows) Assert.IsTrue(restored.WindowAt(key)?.Open, key);
        }

        [Test]
        public void SignalGroupsCoverEveryCoast3PublicJunction()
        {
            var game = Start(true, true);
            var network = game.Traffic;
            var world = game.World.Layout;
            // Count public roads only. The survey stores railways and private approaches too.
            var edges = world.Roads.Take(world.FixedRoadCount).Where(r => !r.Rail && r.Width >= 3 && r.Width <= 10);
            (int, int) Key(Vec3 point) => ((int)System.Math.Round(point.X * 100), (int)System.Math.Round(point.Z * 100));
            var nodes = edges.SelectMany(r => r.Points.Take(2)).GroupBy(Key).Where(g => g.Count() >= 3).Select(g => g.Key);
            var actual = network.Districts.SelectMany(d => d.Nodes).Select(Key).Append(Key(NorthbridgeJunction.Centre));
            // The survey serializes floats as decimal metres before rounding to cm.
            // A midpoint can round to the neighbouring cm in the native packet.
            var pending = new HashSet<(int, int)>(actual);
            Assert.AreEqual(1763, pending.Count);
            foreach (var (x, z) in nodes)
            {
                bool found = false;
                for (int dx = -1; dx <= 1 && !found; dx++)
                    for (int dz = -1; dz <= 1 && !found; dz++) found = pending.Remove((x + dx, z + dz));
                Assert.IsTrue(found, $"Missing controller at {x}, {z}");
            }
            Assert.IsEmpty(pending);
            var fleet = network.Cars.Concat(network.LocalCars).ToList();
            Assert.AreEqual(844, fleet.Select(c => c.Vehicle.SeedKey).Distinct().Count());
            var controlled = fleet.SelectMany(c => c.Stops).Select(s => s.Head.Group).Distinct();
            CollectionAssert.AreEquivalent(Enumerable.Range(0, network.Districts.Count).ToArray(), controlled.ToArray());
            Assert.IsTrue(network.Districts.All(a => a.Approaches.Length > 0 && Vec3.DistanceXZ(a.A, a.B) < 17));
            Assert.IsEmpty(Start(true).Traffic.Districts);
        }

        [Test]
        public void TownTrafficKeepsSignalPhasesAndClearsSharedPassages()
        {
            var game = Start(true, true);
            var network = game.Traffic;
            var w = game.World;
            // Three lines used to wait on one another for the entire rest of the session here.
            game.Player.Position = w.Layout.Ground(2049, 2930) + new Vec3(0, 100, 0);
            var sample = network.LocalCars.Where(c => c.Vehicle.SeedKey == "commuter:local:203790:295770" ||
                c.Vehicle.SeedKey == "commuter:local:201750:290970" || c.Vehicle.SeedKey == "commuter:local:209080:289990").ToArray();
            Assert.AreEqual(3, sample.Length);
            int waits = 0, passes = 0;
            var before = new float[StreetTraffic.Capacity + network.LocalCars.Count];
            var moved = new HashSet<int>();
            for (int tick = 0; tick < 3200; tick++)
            {
                foreach (var c in network.NearbyCars) before[c.Slot] = c.Metres;
                w.Clock.Advance(.25);
                network.Step(.25);
                if (tick == 0) continue;
                foreach (var c in network.NearbyCars)
                {
                    float d = (c.Metres - before[c.Slot] + c.Route.Length) % c.Route.Length;
                    foreach (var mark in c.Stops)
                    {
                        var area = network.Districts[mark.Head.Group];
                        float gap = (mark.Metres - before[c.Slot] + c.Route.Length) % c.Route.Length;
                        if (area.Lit && gap < .2f && c.Speed < .1f && area.Light(mark.Head, game.Now) == NorthbridgeJunction.Light.Red) waits++;
                        if (gap >= d || d < .001f) continue;
                        // Where no light stands they stop and take turns (StreetTurnTests).
                        if (area.Lit) Assert.AreEqual(NorthbridgeJunction.Light.Green, area.Light(mark.Head, game.Now));
                        else Assert.Less(gap, StreetTurnTests.AtTheLine(game.Content.Vehicle(c.Vehicle.DefId)), "Nobody drives over a crossing without lights before stopping");
                        passes++;
                    }
                }
                for (int i = 0; i < sample.Length; i++)
                {
                    if (tick > 1600 && sample[i].Speed > 1) moved.Add(i);
                    for (int j = 0; j < i; j++)
                        Assert.Greater(Vec3.DistanceXZ(sample[i].Vehicle.Position, sample[j].Vehicle.Position), 4.5f);
                }
            }
            Assert.Greater(waits, 0);
            Assert.Greater(passes, 0);
            Assert.AreEqual(3, moved.Count);
        }

        [Test]
        public void PavementsAndCentralCrossingsAlsoAcceptInvitations()
        {
            var game = Start(true, true);
            var w = game.World;
            foreach (var p in new[] { w.Layout.Ground(857, 7063), w.Layout.Ground(1360, 6970), w.Layout.Ground(1465, 7069) })
            {
                game.Player.Position = p;
                game.Streaming.Warm(p);
            }
            var residents = w.Colonists.Values.Where(c => c.SeedKey.StartsWith("survivor:walk:") ||
                NorthbridgeJunction.Crossing(c.SeedKey) >= 0).ToArray();
            Assert.AreEqual(42, residents.Length);
            var bag = game.Player.Inventory;
            bag.ClearAll();
            foreach (var person in residents)
            {
                game.Player.Position = person.Position;
                TestSupport.Build(w, "bed", person.Position + new Vec3(4, 0, 0));
                if (person.WantsCount > 0) Assert.IsTrue(bag.TryAdd(person.WantsItem, person.WantsCount));
                Assert.IsTrue(game.Recruit(person.Id).Ok);
                Assert.IsTrue(person.Recruited);
            }
            Assert.AreEqual(42, residents.Select(c => c.HomeBed).Distinct().Count());
        }

        [Test]
        public void EveryLocalWalkerCanJoinThroughTheNormalOffer()
        {
            var game = Start(true, true);
            var w = game.World;
            var bag = game.Player.Inventory;
            bag.ClearAll();
            int original = w.Colonists.Count;
            var routes = game.Traffic.Districts;
            Assert.AreEqual(1468, routes.Count);
            var keys = new HashSet<string>();
            var bed = TestSupport.Build(w, "bed", game.Player.Position);
            foreach (var area in routes)
            {
                Assert.IsTrue(keys.Add(area.SurvivorKey));
                Assert.IsTrue(game.Traffic.CanMeet(area));
                Assert.IsNotEmpty(area.Name);
                game.Player.Position = w.Layout.Ground(area.A.X, area.A.Z);
                if (area.WantsCount > 0) Assert.IsTrue(bag.TryAdd(area.WantsItem, area.WantsCount));
                var result = game.RecruitPedestrian(area);
                Assert.IsTrue(result.Ok, result.Message);
                Assert.IsTrue(bag.IsEmpty);
                Assert.IsFalse(game.Traffic.CanMeet(area));
                var joined = w.Colonists.Values.Single(c => c.SeedKey == area.SurvivorKey);
                Assert.IsTrue(joined.Recruited);
                Assert.AreEqual(area.Name, joined.Name);
                Assert.AreEqual(bed.Id, joined.HomeBed);
                Assert.IsNotEmpty(joined.Story);
                Assert.AreEqual(2, joined.Skills.Count);
                // Reuse the same free bed for the next independent invitation.
                joined.Recruited = false;
            }
            Assert.AreEqual(original + routes.Count, w.Colonists.Count);
        }

        [Test]
        public void LocalInvitationPreservesThePedestrianAndSuppliesUntilAccepted()
        {
            var game = Start(true, true);
            var world = game.World;
            var bag = game.Player.Inventory;
            bag.ClearAll();
            int initial = world.Colonists.Count;
            var area = game.Traffic.Districts.First(d => d.WantsCount > 0 && Vec3.DistanceXZ(game.Player.Position, d.A) > 40);
            Assert.AreEqual("too_far", game.RecruitPedestrian(area).Code);
            game.Player.Position = world.Layout.Ground(area.A.X, area.A.Z);
            Assert.AreEqual("wants", game.RecruitPedestrian(area).Code);
            Assert.IsTrue(bag.TryAdd(area.WantsItem, area.WantsCount));
            Assert.AreEqual("no_bed", game.RecruitPedestrian(area).Code);
            Assert.AreEqual(area.WantsCount, bag.Available(area.WantsItem));
            Assert.AreEqual(initial, world.Colonists.Count);
            Assert.IsTrue(area.HasPedestrian);
            var bed = TestSupport.Build(world, "bed", game.Player.Position + new Vec3(4, 0, 0));
            for (int i = 0; i < 420 && !area.Walking; i++)
            {
                world.Clock.Advance(.25);
                game.Traffic.Step(.25);
            }
            Assert.IsTrue(area.Walking);
            Assert.IsTrue(world.TrafficDelays.ContainsKey(area.Key));
            game.Player.Position = world.Layout.Ground(area.Position.X, area.Position.Z);
            Assert.IsTrue(game.RecruitPedestrian(area).Ok);
            Assert.IsFalse(game.RecruitPedestrian(area).Ok);
            Assert.IsFalse(area.Walking);
            Assert.IsTrue(bag.IsEmpty);
            var person = world.Colonists.Values.Single(c => c.SeedKey == area.SurvivorKey);
            Assert.AreEqual(person.Position, game.Player.Position);
            var warnings = new List<string>();
            for (int i = 0; i < 2; i++)
            {
                var loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(game.World, "walk", 1), TestSupport.Content, warnings);
                game = new GameSession(TestSupport.Content, loaded);
                Assert.IsEmpty(warnings);
                var resumed = game.Traffic.Districts.Single(d => d.Key == area.Key);
                Assert.IsFalse(resumed.HasPedestrian);
                Assert.IsFalse(loaded.TrafficDelays.ContainsKey(area.Key));
                Assert.IsFalse(game.RecruitPedestrian(resumed).Ok);
                var member = loaded.Colonists.Values.Single(c => c.SeedKey == area.SurvivorKey);
                Assert.AreEqual(person.Id, member.Id);
                Assert.IsTrue(member.Recruited);
                Assert.AreEqual(person.Carry.Id, member.Carry.Id);
                Assert.AreEqual(bed.Id, member.HomeBed);
                Assert.AreEqual(person.Name, member.Name);
            }
        }

        [Test]
        public void ACarPastItsLineStillYieldsToWhoeverIsOnTheCrossing()
        {
            var game = Start(true, true);
            var w = game.World;
            int seen = 0;
            foreach (var area in game.Traffic.Districts.Where(d => d.HasPedestrian && w.Layout.HeightAt(d.A.X, d.A.Z) > 5f).Take(12))
            {
                game.Player.Position = w.Layout.Ground(area.A.X, area.A.Z) + new Vec3(20, 0, 20);
                StreetTraffic.Car car = null;
                float where = 0;
                for (int i = 0; i < 240 && car == null; i++)
                {
                    w.Clock.Advance(.125);
                    game.Traffic.Step(.125);
                    // A car over its stop line with the crossing a few metres ahead of it.
                    foreach (var c in game.Traffic.NearbyCars.Where(c => c.InJunction && !c.Braking && c.Speed > 3))
                        for (float t = .1f; t < .95f && car == null; t += .05f)
                        {
                            Vec3 d = Vec3.Lerp(area.A, area.B, t) - c.Vehicle.Position;
                            float ahead = d.X * c.Forward.X + d.Z * c.Forward.Z, side = System.Math.Abs(d.X * c.Forward.Z - d.Z * c.Forward.X);
                            if (ahead < 5 || ahead > 8 || side > .5f) continue;
                            car = c;
                            where = t;
                        }
                }
                if (car == null) continue;
                seen++;
                // The same moment with somebody on the crossing.
                w.TrafficDelays[area.Key] = where;
                var loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "crossing", 1), TestSupport.Content, new List<string>());
                w.TrafficDelays.Remove(area.Key);
                var again = new GameSession(TestSupport.Content, loaded);
                for (int i = 0; i < 2; i++)
                {
                    loaded.Clock.Advance(.0625);
                    again.Traffic.Step(.0625);
                }
                Assert.IsTrue(again.Traffic.Districts[area.Index].Walking);
                Assert.IsTrue(again.Traffic.NearbyCars.Single(c => c.Vehicle.SeedKey == car.Vehicle.SeedKey).Braking, area.Key);
            }
            Assert.Greater(seen, 2, "Cars were met on their way over a crossing");
        }

        [Test]
        public void LocalDriverAndPedestrianKeepTheirStateAcrossStreamingAndReload()
        {
            var game = Start(true, true);
            var w = game.World;
            var network = game.Traffic;
            var area = network.Districts.OrderBy(d => Vec3.DistanceXZ(d.A, new Vec3(977, 0, 3617))).First();
            game.Player.Position = w.Layout.Ground(area.A.X, area.A.Z);
            for (int i = 0; i < 384 && !area.Walking; i++)
            {
                w.Clock.Advance(.25);
                network.Step(.25);
            }
            Assert.IsTrue(area.Walking);
            Assert.IsTrue(NorthbridgeJunction.Walk(game.Now + area.Offset));
            var progress = area.Progress;
            var key = area.Key;
            game.Player.Position = w.Layout.Ground(7043, 2194);
            w.Clock.Advance(.25);
            network.Step(.25);
            Assert.IsFalse(network.Nearby.Contains(area));
            var car = network.NearbyCars.First(c => !c.InJunction && c.Stops.All(m => Vec3.DistanceXZ(m.Head.Bar, c.Vehicle.Position) > 12));
            game.Player.Position = car.Vehicle.Position + car.Forward * 8;
            Assert.IsTrue(game.Vehicles.Hail(car).Ok);
            for (int i = 0; i < 16; i++) { w.Clock.Advance(.125); network.Step(.125); }
            game.Player.Position = car.Vehicle.Position + new Vec3(1.6f, 0, 0);
            Assert.IsTrue(game.Vehicles.TakeWheel(car).Ok);
            var warnings = new List<string>();
            var loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "coast", 1), TestSupport.Content, warnings);
            var resumed = new GameSession(TestSupport.Content, loaded);
            Assert.IsEmpty(warnings);
            Assert.AreEqual(progress, resumed.Traffic.Districts.Single(d => d.Key == key).Progress, .001f);
            Assert.AreEqual(car.Vehicle.SeedKey, resumed.Vehicles.Current.SeedKey);
            Assert.IsFalse(resumed.Traffic.LocalCars.Any(c => c.Vehicle.SeedKey == car.Vehicle.SeedKey));
            Assert.AreEqual(network.LocalCars.Count, resumed.Traffic.LocalCars.Count);
        }

        [Test]
        public void SignalsHoldAllFourApproachesAndLetPedestriansClearTheRoad()
        {
            var game = Start(true, true);
            var w = game.World;
            game.Player.Position = w.Layout.Ground(1379, 6956);
            game.Streaming.Warm(game.Player.Position);
            var walkers = w.Colonists.Values.Where(c => NorthbridgeJunction.Crossing(c.SeedKey) >= 0).ToArray();
            Assert.AreEqual(4, walkers.Length);
            var origin = walkers.Select(c => c.Position).ToArray();
            var stopped = new HashSet<int>();
            var passed = new HashSet<int>();
            var cars = game.Traffic.Cars;
            var previous = new float[cars.Count];
            for (int tick = 0; tick < 960; tick++)
            {
                for (int i = 0; i < cars.Count; i++) previous[i] = cars[i].ToStop;
                w.Clock.Advance(.25);
                game.Colony.Tick(.25);
                game.Traffic.Step(.25);
                double now = game.Now;
                for (int i = 0; i < cars.Count; i++)
                {
                    var c = cars[i];
                    int arm = c.Route.Arm;
                    if (arm < 0) continue;
                    var light = NorthbridgeJunction.Signal(arm, now);
                    if (previous[i] < 4 && c.ToStop > 10)
                    {
                        Assert.AreEqual(NorthbridgeJunction.Light.Green, light, $"arm {arm} at {now}");
                        passed.Add(arm);
                    }
                    if (c.ToStop < .2f && c.Speed < .1f && light == NorthbridgeJunction.Light.Red) stopped.Add(arm);
                    if (NorthbridgeJunction.Walk(now))
                    {
                        Assert.AreEqual(NorthbridgeJunction.Light.Red, light);
                        Assert.Greater(Vec3.DistanceXZ(c.Vehicle.Position, NorthbridgeJunction.Centre), 13f);
                    }
                }
                for (int i = 0; i < walkers.Length; i++)
                {
                    float d = Vec3.DistanceXZ(origin[i], walkers[i].Position);
                    if (now < 36) Assert.Less(d, .1f);
                    if (now == 48) Assert.Greater(d, 11.5f);
                    if (now == 96) Assert.Less(d, .6f);
                }
            }
            Assert.AreEqual(4, passed.Count);
            // Where the lights before this junction let nobody through too early, somebody comes at red only if he is kept up on the way.
            foreach (var late in cars.Where(c => c.Route.Arm >= 0 && !stopped.Contains(c.Route.Arm)).GroupBy(c => c.Route.Arm).ToArray())
            {
                int arm = late.Key;
                double from = double.MaxValue;
                for (int tick = 0; tick < 2400 && !stopped.Contains(arm); tick++)
                {
                    if (from == double.MaxValue && late.Any(c => c.ToStop > 6 && c.ToStop < 12 && c.Speed > 3)) from = game.Now;
                    var first = late.OrderBy(c => c.ToStop).First();
                    game.Player.Position = game.Now >= from && game.Now < from + 14 ? first.Vehicle.Position + first.Forward * 5 : w.Layout.Ground(1379, 6956);
                    w.Clock.Advance(.25);
                    game.Traffic.Step(.25);
                    foreach (var c in late)
                        if (c.ToStop < .2f && c.Speed < .1f && NorthbridgeJunction.Signal(arm, game.Now) == NorthbridgeJunction.Light.Red) stopped.Add(arm);
                }
            }
            Assert.AreEqual(4, stopped.Count);
        }

        [Test]
        public void BlockedCrossingWaitsForNextWalkAndOthersFinishAcrossReload()
        {
            var game = Start(true, true);
            game.Player.Position = game.World.Layout.Ground(1379, 6956);
            game.Streaming.Warm(game.Player.Position);
            var point = NorthbridgeJunction.Point(1, 9.4f, 0);
            var parked = VehicleService.Create(game.World, game.Content, game.Content.Vehicle("sedan"),
                game.World.Layout.Ground(point.X, point.Z), 0);
            game.World.AddVehicle(parked);

            float FromKerb(int arm)
            {
                var person = game.World.Colonists.Values.Single(c => c.SeedKey == NorthbridgeJunction.Walker(arm));
                return Vec3.DistanceXZ(person.Position, person.Anchor);
            }

            void Advance(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    game.World.Clock.Advance(.25);
                    game.Colony.Tick(.25);
                    game.Traffic.Step(.25);
                }
            }

            for (int cycle = 0; cycle < 2; cycle++)
            {
                Advance(159); // 39.75 seconds, during pedestrian clearance.
                var distances = Enumerable.Range(0, 4).Select(FromKerb).ToArray();
                var warnings = new List<string>();
                var data = SaveSerializer.Serialize(game.World, "crossing", 1);
                game = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(data, TestSupport.Content, warnings));
                Assert.IsEmpty(warnings);
                game.Streaming.Warm(game.Player.Position);
                for (int arm = 0; arm < 4; arm++) Assert.AreEqual(distances[arm], FromKerb(arm), .01f);
                Advance(33);
                for (int arm = 0; arm < 4; arm++)
                {
                    bool far = cycle == 0 ? arm != 1 : arm == 1;
                    if (far) Assert.Greater(FromKerb(arm), 11.5f);
                    else Assert.Less(FromKerb(arm), .6f);
                }
                if (cycle == 0) game.World.RemoveVehicle(parked.Id);
            }
        }

        [Test]
        public void CrossingRemainsClearWhenArrivingFromAnUnloadedDistrict()
        {
            var game = Start(true, true);
            var w = game.World;
            game.Player.Position = w.Layout.Ground(952, 3657);
            for (int tick = 0; tick < 960; tick++)
            {
                w.Clock.Advance(.125);
                game.Traffic.Step(.125);
                if (NorthbridgeJunction.Walk(game.Now))
                    foreach (var car in game.Traffic.Cars)
                        Assert.Greater(Vec3.DistanceXZ(car.Vehicle.Position, NorthbridgeJunction.Centre), 13f);
                if (tick == 670) game.Player.Position = w.Layout.Ground(1379, 6956);
            }
        }

        [Test]
        public void SignalRespectsStoppingDistanceAtSecondaryLights()
        {
            var game = Start(true, true);
            var traffic = game.Traffic;
            game.Player.Position = game.World.Layout.Ground(1360, 6970);
            for (int i = 0; i < 480; i++)
            {
                game.World.Clock.Advance(1d / 30);
                traffic.Step(1d / 30);
                foreach (var car in traffic.Cars)
                {
                    if (car.Speed < 5 || car.InJunction) continue;
                    foreach (var mark in car.Stops)
                    {
                        float gap = (mark.Metres - car.Metres + car.Route.Length) % car.Route.Length;
                        if (gap > 1) continue;
                        game.Player.Position = car.Vehicle.Position + car.Forward * 8;
                        Assert.IsFalse(car.CanPullOver());
                        Assert.IsFalse(game.Vehicles.Hail(car).Ok);
                        Assert.AreEqual(0, car.HailedUntil);
                        return;
                    }
                }
            }
            Assert.Fail("No car approached a secondary stop line.");
        }

        [Test]
        public void SignalledDriverHoldsStillAtVariableFrameRates()
        {
            var game = Start(true, true);
            var car = game.Traffic.Cars[1];
            game.Player.Position = car.Vehicle.Position + new Vec3(car.Forward.Z, 0, -car.Forward.X) * 3;
            Assert.IsTrue(game.Vehicles.Hail(car).Ok);
            var start = car.Vehicle.Position;
            for (int i = 0; i < 480; i++)
            {
                double dt = i % 2 == 0 ? 1d / 90 : 1d / 180;
                game.World.Clock.Advance(dt);
                game.Traffic.Step(dt);
                Assert.IsFalse(car.InJunction);
                if (i > 144) Assert.Less(car.Speed, .1f);
            }
            Assert.That(Vec3.DistanceXZ(start, car.Vehicle.Position), Is.InRange(.1f, 4.9f));
        }

        [Test]
        public void FlagDownTakeWheelAndReloadWithoutRespawning()
        {
            var game = Start(true, true);
            var w = game.World;
            var traffic = game.Traffic;
            var car = traffic.Cars[1];
            Assert.IsFalse(game.Vehicles.Hail(car).Ok);
            game.Player.Position = car.Vehicle.Position + car.Forward * 8;
            Assert.IsTrue(game.Vehicles.Hail(car).Ok);
            Assert.IsFalse(game.Vehicles.TakeWheel(car).Ok);
            for (int i = 0; i < 16; i++)
            {
                w.Clock.Advance(.125);
                traffic.Step(.125);
            }
            Assert.Less(car.Speed, .1f);
            game.Player.Position = car.Vehicle.Position + new Vec3(1.6f, 0, 0);
            Assert.IsTrue(game.Vehicles.TakeWheel(car).Ok);
            var v = game.Vehicles.Current;
            Assert.AreEqual(car.Vehicle.SeedKey, v.SeedKey);
            Assert.AreEqual(car.Vehicle.Paint, v.Paint);
            Assert.IsTrue(v.EngineOn && v.KeyInIgnition && v.Fuel > 0 && v.Storage != null);
            Assert.IsFalse(game.Vehicles.TakeWheel(car).Ok);
            Assert.AreEqual(47, traffic.Cars.Count);
            var warnings = new List<string>();
            var loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "driving", 1), TestSupport.Content, warnings);
            var resumed = new GameSession(TestSupport.Content, loaded);
            Assert.IsEmpty(warnings);
            Assert.AreEqual(v.Id, resumed.Vehicles.Current.Id);
            Assert.AreEqual(1, loaded.Vehicles.Values.Count(c => c.SeedKey == v.SeedKey));
            Assert.IsFalse(resumed.Traffic.Cars.Any(c => c.Vehicle.SeedKey == v.SeedKey));
            Assert.IsTrue(resumed.Vehicles.Exit().Ok);
            Assert.IsTrue(resumed.Vehicles.Enter(v.Id).Ok);
            Assert.IsTrue(resumed.Vehicles.ToggleEngine().Ok);
            // Removal splices the remaining cars together, including the loop seam.
            loaded.Clock.Advance(.25);
            resumed.Traffic.Step(.25);
            Assert.AreEqual(47, resumed.Traffic.Cars.Count);
        }

        [Test]
        public void CommutersYieldQueueAndResumeAcrossSave()
        {
            var game = Start(true, true);
            var w = game.World;
            var cars = game.Traffic.Cars;
            Assert.AreEqual(48, cars.Count);
            Assert.AreEqual(48, cars.Select(c => c.Vehicle.SeedKey).Distinct().Count());
            var first = cars[0];
            var target = first.Route.Sample(first.Phase + .95, out _, out _);
            game.Player.Position = w.Layout.Ground(target.X, target.Z);
            var origin = first.Vehicle.Position;
            for (int i = 0; i < 160; i++)
            {
                w.Clock.Advance(.25);
                game.Traffic.Step(.25);
                Assert.Greater(Vec3.DistanceXZ(first.Vehicle.Position, target), 3.8f);
                for (int j = 0; j < 8; j++)
                    Assert.Greater(Vec3.DistanceXZ(cars[j].Vehicle.Position, cars[(j + 1) % 8].Vehicle.Position), 5.7f);
            }
            Assert.Greater(first.Delay, 35);
            Assert.Greater(Vec3.DistanceXZ(origin, first.Vehicle.Position), 2);
            Assert.Greater(cars[7].Delay, 10);
            var warnings = new List<string>();
            var loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "traffic", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            var resumed = new GameSession(TestSupport.Content, loaded);
            for (int i = 0; i < cars.Count; i++)
            {
                var copy = resumed.Traffic.Cars[i].Vehicle;
                Assert.AreEqual(cars[i].Vehicle.SeedKey, copy.SeedKey);
                Assert.Less(Vec3.DistanceXZ(cars[i].Vehicle.Position, copy.Position), .01f);
            }
            resumed.Player.Position = w.Layout.Ground(1465, 7069);
            for (int i = 0; i < 24; i++)
            {
                loaded.Clock.Advance(.25);
                resumed.Traffic.Step(.25);
            }
            Assert.Greater(Vec3.DistanceXZ(first.Vehicle.Position, resumed.Traffic.Cars[0].Vehicle.Position), 20);
            Assert.IsEmpty(Start(true).Traffic.Cars);
        }

        [Test]
        public void CommuterCircuitsLeaveParkedCarsClearForAFullLap()
        {
            var game = Start(true, true);
            var world = game.World.Layout;
            var parked = new List<VehicleSeed>();
            for (int x = 0; x < world.ChunksAcross; x++)
                for (int z = 0; z < world.ChunksAcross; z++)
                {
                    var chunk = new ChunkContent(x, z);
                    world.Chunks.Populate(world, chunk);
                    parked.AddRange(chunk.Vehicles);
                }
            // 220 at the kerbs, and those that belong to a building or a station beside them.
            Assert.AreEqual(220, parked.Count(v => !v.Key.StartsWith(BasinWorld.ServicePrefix)));
            var routes = game.Traffic.Cars.Select(c => c.Route).Distinct().ToArray();
            Assert.AreEqual(8, routes.Length);
            foreach (var route in routes)
                for (double t = 0; t < route.Period; t += .1)
                {
                    var position = route.Sample(t, out _, out _);
                    foreach (var car in parked)
                        if (Vec3.DistanceXZ(position, car.Position) < 2.65f)
                            Assert.Fail("Commuter passes too close to " + car.Key);
                }
        }

        [Test]
        public void PavementWalkersKeepTheirRoutesAndStopForConversation()
        {
            var game = Start(true, true);
            var world = game.World;
            game.Player.Position = world.Layout.Ground(1360, 6970);
            game.Streaming.Warm(game.Player.Position);
            var locals = world.Colonists.Values.Where(c => c.SeedKey.StartsWith("survivor:walk:") &&
                Vec3.DistanceXZ(c.Position, game.Player.Position) < 55).ToArray();
            Assert.GreaterOrEqual(locals.Length, 4);
            var origins = locals.Select(c => c.Position).ToArray();
            var distances = new float[locals.Length];
            for (int step = 0; step < 128; step++)
            {
                world.Clock.Advance(.25);
                game.Colony.Tick(.25);
                for (int i = 0; i < locals.Length; i++)
                    distances[i] = System.Math.Max(distances[i], Vec3.DistanceXZ(origins[i], locals[i].Position));
            }
            foreach (var distance in distances) Assert.Greater(distance, 8);
            game.Player.Position = locals[0].Position;
            game.Colony.Tick(.25);
            Assert.IsFalse(locals[0].HasMoveTarget);
        }

        [Test]
        public void LeavingWorldJoinsPendingTilesWithoutPublishingThem()
        {
            var layout = WorldGenerator.Generate(20261107, 3, coast: true);
            Assert.IsTrue(layout.RequestChunk(2, 13));
            Assert.AreEqual(1, layout.PendingChunks);
            layout.FinishChunkRequests();
            Assert.AreEqual(0, layout.PendingChunks);
            Assert.IsFalse(layout.HasChunk(2, 13));
            layout.FinishChunkRequests();
        }

        [Test]
        public void VisitedCoastTilesReceiveMarketsOnceAndKeepEmptyShelves()
        {
            var g = Start(true, true);
            var w = g.World;
            var square = w.Layout.Ground(857, 7063);
            var tile = w.Layout.EnsureChunk(WorldLayout.ChunkOf(square.X), WorldLayout.ChunkOf(square.Z));
            const string key = "market:851:7054";
            // A previously visited tile in a coast3 save has the original seed marker.
            w.SeededChunks.Add(tile.Key);
            Assert.IsNull(w.StructureAtKey(key));
            g.Streaming.Warm(square);
            var stall = w.StructureAtKey(key);
            Assert.IsNotNull(stall);
            Assert.AreEqual(1, w.Colonists.Values.Count(c => c.SeedKey == "survivor:" + key));
            stall.Storage.ClearAll();
            var warnings = new List<string>();
            var loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "empty", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            var resumed = new GameSession(TestSupport.Content, loaded);
            resumed.Streaming.Warm(square);
            resumed.Streaming.Warm(square);
            Assert.AreEqual(1, loaded.Colonists.Values.Count(c => c.SeedKey == "survivor:" + key));
            Assert.AreEqual(1, loaded.Structures.Values.Count(s => s.SeedKey == key));
            Assert.AreEqual(stall.Id, loaded.StructureAtKey(key).Id);
            Assert.IsTrue(loaded.StructureAtKey(key).Storage.IsEmpty);
        }

        [Test]
        public void MarketAislesHaveDayShiftsAndPersistentCounters()
        {
            var g = Start(true, true);
            var w = g.World;
            var square = w.Layout.Ground(1465, 7069);
            g.Player.Position = square;
            g.Streaming.Warm(square);
            const string key = "market:1459:7060";
            var neighbour = w.Colonists.Values.Single(c => c.SeedKey == "survivor:" + key);
            var start = neighbour.Position;
            Assert.IsFalse(w.Clock.IsNight);
            float walked = 0;
            for (int i = 0; i < 180; i++)
            {
                w.Clock.Advance(.25);
                g.Colony.Tick(.25);
                walked = System.Math.Max(walked, Vec3.DistanceXZ(start, neighbour.Position));
                Assert.AreEqual(start.Z, neighbour.Position.Z, .01f);
            }
            Assert.Greater(walked, 3.8f);
            var counter = w.StructureAtKey(key);
            g.Player.Position = counter.Position + new Vec3(0, 0, 1.4f);
            g.Colony.Tick(.25);
            Assert.IsFalse(neighbour.HasMoveTarget);
            Assert.IsTrue(g.CanAccess(counter.Storage.Id, out _));
            counter.Storage.ClearAll();
            counter.Storage.AddUpTo("bandage", 3);

            var warnings = new List<string>();
            var loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "market", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            var resumed = new GameSession(TestSupport.Content, loaded);
            resumed.Streaming.Warm(square);
            var same = loaded.Colonists.Values.Single(c => c.SeedKey == "survivor:" + key);
            Assert.AreEqual(neighbour.Id, same.Id);
            Assert.Less(Vec3.DistanceXZ(neighbour.Position, same.Position), .01f);
            Assert.AreEqual(3, loaded.StructureAtKey(key).Storage.Count("bandage"));
            loaded.Clock.Advance((23 - loaded.Clock.Hours24) * loaded.Clock.SecondsPerGameHour);
            resumed.Player.Position = square;
            for (int i = 0; i < 32; i++) resumed.Colony.Tick(.25);
            Assert.Less(Vec3.DistanceXZ(start, same.Position), .81f);
        }

        [Test]
        public void NobodyWaitsForABusWithTheInfectedOnTheirHeels()
        {
            var g = Start();
            var basin = (BasinWorld)g.World.Layout.Chunks;
            var a = basin.Stops.First(o => o.Mode == "Bus");
            var b = basin.Stops.Last(o => o.Mode == "Bus");
            g.Player.Position = a.Arrival;
            g.Streaming.Warm(a.Arrival);
            g.World.Zombies.Clear();
            g.Threats.SpawningEnabled = false;
            Assert.IsTrue(g.CheckBoarding(a, b, out double departs, out double due).Ok);
            Assert.IsTrue(g.Timetable(a, b, out int journey, out double wait).Ok);
            double minute = g.World.Clock.SecondsPerGameHour / 60;
            Assert.AreEqual(g.Now + wait * minute, departs, 1e-6);
            Assert.AreEqual(departs + journey * minute, due, 1e-6);

            ZombieState z = g.Zombies.Spawn(g.Player.Position + new Vec3(6f, 0f, 0f), "wanderer", DeterministicRandom.Derive(5, "test"));
            void Is(bool allowed, ZombieMode mode, float awareness, float metres, string why)
            {
                z.Mode = mode;
                z.Awareness = awareness;
                z.Position = g.Player.Position + new Vec3(metres, 0f, 0f);
                Assert.AreEqual(allowed, g.CheckBoarding(a, b, out _, out _).Ok, why);
            }
            Is(true, ZombieMode.Idle, 0f, 6f, "it has not noticed");
            Is(true, ZombieMode.Chase, 0.4f, 6f, "it is after somebody else");
            Is(true, ZombieMode.Chase, 1f, GameSession.HuntedAtStop + 5f, "far enough behind");
            Is(false, ZombieMode.Chase, 1f, 6f, "on their heels");
            Is(false, ZombieMode.Attack, 1f, 1.5f, "at their throat");
            StringAssert.Contains("cannot wait", g.CanWaitHere().Message);
            Assert.IsTrue(g.CheckDeparture(a, b, out _).Ok, "Freight goes all the same.");

            // Aboard, it can no longer get at them.
            float health = g.Player.Vitals.Health;
            for (int i = 0; i < 40; i++)
            {
                g.ReportPlayerTransform(g.Player.Position, 0f, new PlayerActivity { Flying = true });
                g.Update(0.25);
            }
            Assert.AreEqual(health, g.Player.Vitals.Health, 0.5f);
            Assert.IsEmpty(g.Player.Vitals.Wounds);
        }

        [TestCase("Bus")]
        [TestCase("Rail")]
        [TestCase("Air")]
        [TestCase("Ferry")]
        public void CargoPersistsAndWaitsForFreeSpace(string mode)
        {
            var g = Start();
            var basin = (BasinWorld)g.World.Layout.Chunks;
            var a = basin.Stops.First(o => o.Mode == mode);
            var b = basin.Stops.Last(o => o.Mode == mode);
            g.Player.Position = a.Arrival;
            g.Streaming.Warm(a.Arrival);
            var source = g.World.StructureAtKey(a.Key);
            Assert.NotNull(source);
            Assert.IsTrue(source.Storage.TryAdd("bandage", 2));
            Assert.IsFalse(g.Dispatch(a, a).Ok);
            Assert.IsTrue(g.Dispatch(a, b).Ok);
            Assert.IsFalse(g.Dispatch(a, b).Ok);
            Assert.IsTrue(source.Storage.IsEmpty);
            var warnings = new List<string>();
            var saved = SaveSerializer.Serialize(g.World, "freight", 1);
            var w = SaveSerializer.Deserialize(saved, TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            Assert.AreEqual(10240, w.Layout.Size);
            Assert.IsTrue(w.Settings.IsCoast());
            Assert.AreEqual(2, w.Freight.Single().Contents.Count("bandage"));
            var resumed = new GameSession(TestSupport.Content, w);
            resumed.Player.Position = b.Arrival;
            resumed.Streaming.Warm(b.Arrival);
            var locker = w.StructureAtKey(b.Key).Storage;
            resumed.Update(.1);
            Assert.IsTrue(locker.IsEmpty);
            for (int j = 0; j < locker.SlotCount; j++) locker.SetSlotRaw(j, new ItemStack("empty_bottle", 1));
            w.Clock.Advance(w.Freight.Single().Due);
            for (int i = 0; i < 4; i++) resumed.Update(.25);
            Assert.AreEqual(2, w.Freight.Single().Contents.Count("bandage"));
            locker.ClearAll();
            for (int i = 0; i < 5; i++) resumed.Update(.25);
            Assert.IsEmpty(w.Freight);
            Assert.AreEqual(2, locker.Count("bandage"));
            var restored = SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "freight", 2), TestSupport.Content, warnings);
            Assert.IsEmpty(restored.Freight);
            Assert.AreEqual(2, restored.StructureAtKey(b.Key).Storage.Count("bandage"));
        }

        [TestCase(false, false, false)]
        [TestCase(true, false, false)]
        [TestCase(true, true, false)]
        [TestCase(true, true, true)]
        public void AllCoastalFurnitureHasAWorkingCommandAtItsUsePoint(bool metro, bool hillside, bool furnished)
        {
            var g = Start(metro, hillside, furnished);
            var world = g.World.Layout;
            var ids = new HashSet<string>();
            int used = 0, fixtures = 0;
            int towers = 0, twentyStoreys = 0, cloakrooms = 0, seats = 0, locals = 0, streetItems = 0, markets = 0;
            var neighbours = new HashSet<string>();
            var audit = new List<string>();
            for (int x = 0; x < world.ChunksAcross; x++)
                for (int z = 0; z < world.ChunksAcross; z++)
                {
                    var c = new ChunkContent(x, z);
                    world.Chunks.Populate(world, c);
                    if (hillside)
                    {
                        streetItems += c.StreetSides.Count;
                        seats += c.StreetSides.Count(s => s.Detail == ChunkContent.Kerb.Bench);
                        foreach (var npc in c.Survivors)
                        {
                            Assert.IsTrue(neighbours.Add(npc.Key), npc.Key);
                            if (npc.Key.StartsWith("survivor:ward:")) locals++;
                            if (npc.Key.StartsWith("survivor:market:"))
                            {
                                markets++;
                                Assert.AreEqual(1, c.Fixtures.Count(f => "survivor:" + f.Key == npc.Key && f.DefId == "loot_counter"));
                            }
                        }
                    }
                    foreach (var b in c.Blocks)
                    {
                        var placed = BuildingPlans.PlaceCityBlock(b);
                        var p = placed.Plan;
                        if (hillside)
                        {
                            Assert.IsTrue(p.Hillside);
                            cloakrooms += p.Rooms.Count(r => r.Floor == 0 && r.Function == "cloakroom");
                            if (b.Position.X < 2380 && b.Position.Z > 5870 && b.Position.Z < 8110 && b.Kind == "city_tower")
                            {
                                Assert.That(p.Floors, Is.InRange(9, 20));
                                towers++;
                                if (p.Floors == 20) twentyStoreys++;
                            }
                        }
                        audit.Add(p.Id + "\t" + p.Decor.Count(d => d.TryVolume(out _)) + "\t" + p.Fixtures.Count);
                        if (!ids.Add(p.Id)) Assert.Fail("Duplicate plan " + p.Id);
                        g.City.SeedFloors(placed, 0, p.Floors - 1);
                        foreach (var f in p.Fixtures)
                        {
                            if (g.Content.Building(f.DefId) == null || !ids.Add(f.Key)) Assert.Fail(f.DefId + " " + f.Key);
                            var s = g.World.StructureAtKey(f.Key);
                            if (s == null || s.DefId != f.DefId || !s.IsComplete || (f.DefId.StartsWith("loot_") && s.Storage == null))
                                Assert.Fail("Missing fixture or storage " + f.Key);
                            g.Player.Position = s.Position;
                            if (s.Storage != null)
                            {
                                if (!g.CanAccess(s.Storage.Id, out string reason)) Assert.Fail(f.Key + " " + reason);
                            }
                            else if (s.DefId.StartsWith("door_"))
                            {
                                if (s.DoorLocked)
                                {
                                    g.Player.Inventory.ClearAll();
                                    if (g.ToggleDoor(s.Id).Ok) Assert.Fail("Opened without a key " + f.Key);
                                    g.Player.Inventory.TryAddStack(new ItemStack("key", 1, 0, s.LockId));
                                }
                                if (!g.ToggleDoor(s.Id).Ok || !s.DoorOpen || !g.ToggleDoor(s.Id).Ok || s.DoorOpen)
                                    Assert.Fail("Door could not cycle " + f.Key);
                            }
                            else if (s.DefId == "stove")
                            {
                                if (!g.StationsInRange().Contains("campfire")) Assert.Fail("Missing cooking station " + f.Key);
                            }
                            else if (!g.SetSpawnPoint(s.Id).Ok || g.Player.SpawnStructureId != s.Id)
                                Assert.Fail("Cannot set bed " + f.Key);
                            g.World.RemoveStructure(s.Id);
                            fixtures++;
                        }
                        for (int i = 0; i < p.Decor.Count; i++)
                        {
                            var d = p.Decor[i];
                            if (!d.TryVolume(out var size)) continue;
                            var use = d.UsePoint();
                            g.Player.Position = placed.ToWorld(use.X, use.Z, d.Floor);
                            g.Player.Vitals.Hygiene = 45;
                            g.Player.Vitals.Bladder = 65;
                            g.Player.Vitals.Stamina = 30;
                            if (d.Kind == "washer" || d.Kind == "shower" || d.Kind == "bathtub")
                            {
                                g.Player.Inventory.ClearAll();
                                g.Player.Inventory.TryAdd("water_bottle", 1);
                                g.Worn.SetSlotRaw(0, new ItemStack("bandage", 1, state: new ItemState(dirt: .7f)));
                            }
                            var target = placed.ToWorld(d.X, d.Z, d.Floor) + new Vec3(0, size.Y / 2, 0);
                            string key = p.Id + ":fitting:" + i + ":" + d.Kind;
                            var result = g.UseFitting(d.Kind, key, target, out var store);
                            if (!result.Ok || (GameSession.ActionFor(d.Kind) == FittingAction.Store) != (store != null))
                                Assert.Fail(key + " " + result.Message);
                            used++;
                        }
                    }
                }
            if (hillside)
            {
                Assert.AreEqual(43, towers);
                Assert.AreEqual(3, twentyStoreys);
                Assert.AreEqual(1169, cloakrooms);
                Assert.AreEqual(1710, streetItems);
                Assert.AreEqual(209, seats);
                Assert.AreEqual(18, locals);
                Assert.AreEqual(10, markets);
                Assert.AreEqual(38, neighbours.Count(k => k.StartsWith("survivor:walk:")));
            }
            // Counts per building also catch cancellations hidden by world totals.
            audit.Sort(System.StringComparer.Ordinal);
            uint digest = 2166136261;
            foreach (string row in audit)
                foreach (char c in row) digest = unchecked((digest ^ c) * 16777619);
            Assert.AreEqual(hillside ? 5162 : metro ? 4632 : 3407, audit.Count);
            Assert.AreEqual(furnished ? 0xd4c1f6b0u : hillside ? 0x86b0e2f2u : metro ? 0x465914ccu : 0x4a26bbaeu, digest);
            // On the newest coast 48 lobbies have a desk with two things to search behind it, and 778 seats, tables and the like.
            Assert.AreEqual(furnished ? 150304 : hillside ? 130539 + 778 : metro ? 117443 : 76918, used);
            Assert.AreEqual(hillside ? 268999 + 96 : metro ? 253189 : 130861, fixtures);
        }
    }
}
