using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    public sealed class CoastTests
    {
        private static GameSession Start()
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.CoastContent;
            return NewGameFactory.Create(TestSupport.Content, 20261107, settings);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static System.WeakReference LeaveWorld()
        {
            var layout = WorldGenerator.Generate(20261107, 3, coast: true);
            layout.HeightAt(800, 800);
            return new System.WeakReference(layout.Height);
        }

        [Test]
        public void LastSampleDoesNotRootThePreviousWorld()
        {
            var old = LeaveWorld();
            System.GC.Collect();
            System.GC.WaitForPendingFinalizers();
            System.GC.Collect();
            Assert.IsFalse(old.IsAlive);
        }

        [Test]
        public void TimetableConnectsEveryStopAndRefusesRemoteBoarding()
        {
            var g = Start();
            var w = g.World;
            var coast = (BasinWorld)w.Layout.Chunks;
            Assert.AreEqual(10240, w.Layout.Size);
            Assert.AreEqual(24, coast.Stops.Count);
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
            Assert.AreEqual(234, routes);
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

        [Test]
        public void AllCoastalFurnitureHasAWorkingCommandAtItsUsePoint()
        {
            var g = Start();
            var world = g.World.Layout;
            var ids = new HashSet<string>();
            int used = 0, fixtures = 0;
            var audit = new List<string>();
            for (int x = 0; x < world.ChunksAcross; x++)
                for (int z = 0; z < world.ChunksAcross; z++)
                {
                    var c = new ChunkContent(x, z);
                    world.Chunks.Populate(world, c);
                    foreach (var b in c.Blocks)
                    {
                        var placed = BuildingPlans.PlaceCityBlock(b);
                        var p = placed.Plan;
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
            // Counts per building also catch cancellations hidden by world totals.
            audit.Sort(System.StringComparer.Ordinal);
            uint digest = 2166136261;
            foreach (string row in audit)
                foreach (char c in row) digest = unchecked((digest ^ c) * 16777619);
            Assert.AreEqual(3407, audit.Count);
            Assert.AreEqual(0x4a26bbaeu, digest);
            Assert.AreEqual(76918, used);
            Assert.AreEqual(130861, fixtures);
        }
    }
}
