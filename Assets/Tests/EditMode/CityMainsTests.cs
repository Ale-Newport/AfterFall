using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Taps, sockets, fridges and signals of the city on mains that fail.</summary>
    public sealed class CityMainsTests
    {
        private static readonly Vec3 Middle = new Vec3(1360, 0, 6970);

        private static GameSession Start(MainsEnd mains, OutbreakMode mode = OutbreakMode.FirstDays, int seed = 20261107)
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            settings.Outbreak = mode;
            settings.Mains = mains;
            return NewGameFactory.Create(TestSupport.Content, seed, settings);
        }

        /// <summary>The survivor in front of a fixture in a kitchen of Northbridge.</summary>
        private static GameSession AtFixture(GameSession g, string def, out Structure fixture)
        {
            g = OutbreakTests.StandAt(g, Middle);
            fixture = Fixtures(g, def).OrderBy(s => Vec3.Distance(s.Position, g.Player.Position)).First();
            string key = fixture.SeedKey;
            g.Player.Position = fixture.Position;
            g.World.Settings.SurvivalDrain = 0;
            Assert.AreNotEqual(BuildingFootprints.Outside, g.Buildings.At(g.World.Layout, fixture.Position), key);
            return g;
        }

        private static List<Structure> Fixtures(GameSession g, string def)
        {
            // Floors are only furnished when somebody comes near.
            ChunkContent c = g.World.Layout.EnsureChunk(WorldLayout.ChunkOf(Middle.X), WorldLayout.ChunkOf(Middle.Z));
            foreach (PropPlacement b in c.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)).Take(14)) g.City.SeedFloors(BuildingPlans.PlaceCityBlock(b), 0, 2);
            List<Structure> found = g.World.Structures.Values.Where(s => s.DefId == def && !s.PlayerBuilt && Vec3.DistanceXZ(s.Position, Middle) < 700).ToList();
            Assert.IsNotEmpty(found, "No " + def + " around");
            return found;
        }

        [Test]
        public void ThePlayerChoosesWhenPowerAndWaterFail()
        {
            OutbreakTimeline normal = Start(MainsEnd.AfterTheFall).Outbreak, off = Start(MainsEnd.FromTheStart).Outbreak, late = Start(MainsEnd.WeeksLater).Outbreak, never = Start(MainsEnd.Never).Outbreak;
            foreach (OutbreakTimeline.Place p in normal.Places)
            {
                double start = normal.TimeOf(0), end = normal.TimeOf(900);
                if (p.HoldsOut)
                {
                    foreach (OutbreakTimeline t in new[] { normal, off, late, never })
                        Assert.IsTrue(t.MainsAt(t.Find(p.Id), end) == 1f && t.WaterRuns(t.Find(p.Id), end), "A place that holds out keeps both: " + p.Id);
                    continue;
                }
                Assert.That(p.DryAt - p.DarkAt, Is.InRange(OutbreakTimeline.WaterLeast, OutbreakTimeline.WaterMost), p.Id);
                Assert.IsTrue(normal.WaterRuns(p, normal.TimeOf(p.DarkAt + 20)), "The taps outlast the lamps: " + p.Id);
                Assert.IsFalse(normal.WaterRuns(p, normal.TimeOf(p.DryAt + .1)), p.Id);
                Assert.IsTrue(off.MainsAt(off.Find(p.Id), start) == 0f && !off.WaterRuns(off.Find(p.Id), start), p.Id);
                Assert.AreEqual(p.DarkAt + OutbreakTimeline.MainsDelay, late.Find(p.Id).DarkAt, 1e-9, p.Id);
                Assert.AreEqual(p.DryAt + OutbreakTimeline.MainsDelay, late.Find(p.Id).DryAt, 1e-9, p.Id);
                Assert.IsTrue(never.MainsAt(never.Find(p.Id), end) == 1f && never.WaterRuns(never.Find(p.Id), end), p.Id);
                int cuts = 0;
                for (double h = p.FallsAt; h < p.FallsAt + OutbreakTimeline.FallingHours; h += .02)
                {
                    if (normal.MainsAt(p, normal.TimeOf(h)) > 0f) continue;
                    cuts++;
                    Assert.IsTrue(normal.WaterRuns(p, normal.TimeOf(h)), "Water runs through a cut: " + p.Id);
                    Assert.AreEqual(0f, never.MainsAt(never.Find(p.Id), never.TimeOf(h)), "It still fails now and then: " + p.Id);
                }
                Assert.Greater(cuts, 5, p.Id);
            }
        }

        [Test]
        public void PoweredHoursAreTheTimeTheLampsWereOn()
        {
            OutbreakTimeline t = Start(MainsEnd.AfterTheFall).Outbreak;
            OutbreakTimeline.Place p = t.Find("northbridge");
            Assert.AreEqual(10, t.PoweredHours(p, t.TimeOf(1), t.TimeOf(11)), 1e-6);
            Assert.AreEqual(0, t.PoweredHours(p, t.TimeOf(p.DarkAt + 1), t.TimeOf(p.DarkAt + 9)), 1e-9);
            double counted = 0;
            for (double h = p.FallsAt - 2 + .001; h < p.DarkAt + 5; h += .002) counted += t.MainsAt(p, t.TimeOf(h)) == 1f ? .002 : 0;
            Assert.AreEqual(counted, t.PoweredHours(p, t.TimeOf(p.FallsAt - 2), t.TimeOf(p.DarkAt + 5)), .1);
        }

        [Test]
        public void ARunningTapGivesADrinkThenFullBottlesThenAWash()
        {
            GameSession g = AtFixture(Start(MainsEnd.AfterTheFall), "loot_sink", out Structure sink);
            Vec3 at = sink.Position;
            Inventory bag = g.Player.Inventory;
            bag.ClearAll();
            Assert.IsTrue(bag.TryAdd("empty_bottle", 7));
            int slot = Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).IsEmpty);
            string canteen = g.Content.Items.All.First(d => FluidRules.CanHold(d, g.Content.Fluid("water")) && d.Fluid.CapacityMl >= 400).Id;
            Assert.IsTrue(bag.TryAdd(canteen, 1, -1, ItemState.Default));
            g.Player.Vitals.Thirst = 40;
            g.Player.Vitals.Hygiene = 30;
            void Later() => TestSupport.Run(g, 6);

            Assert.AreEqual(TapUse.Drink, g.UseOfTap(at));
            Assert.AreEqual("", g.InHandAtTap(at), "out of the hand");
            OpResult r = g.UseTap(at);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(75, g.Player.Vitals.Thirst, .5f);
            Assert.AreEqual("busy", g.UseTap(at).Code, "One thing at a time");
            Later();
            Assert.IsTrue(g.UseTap(at).Ok);
            Later();
            Assert.AreEqual(TapUse.Fill, g.UseOfTap(at));
            Assert.AreEqual("empty_bottle", g.InHandAtTap(at));
            Assert.AreEqual("Filled 5 bottles with clean water.", g.UseTap(at).Message);
            Later();
            Assert.AreEqual("Filled 2 bottles with clean water.", g.UseTap(at).Message);
            Assert.AreEqual(7, bag.Count("water_bottle"));
            Assert.AreEqual(0, bag.Count("empty_bottle"));
            Later();
            Assert.IsTrue(g.UseTap(at).Ok, "The canteen");
            Assert.AreEqual("water", FluidRules.FluidOf(Enumerable.Range(0, bag.SlotCount).Select(bag.GetSlot).First(s => s.ItemId == canteen)), "Clean water, not river water");
            Later();
            g.Player.Vitals.Hygiene = 30;
            Assert.AreEqual(TapUse.Wash, g.UseOfTap(at));
            Assert.IsTrue(g.UseTap(at).Ok);
            Assert.AreEqual(65, g.Player.Vitals.Hygiene, .5f);
            Later();
            g.Player.Vitals.Hygiene = 100;
            Assert.AreEqual(TapUse.None, g.UseOfTap(at));
            Assert.AreEqual("nothing", g.UseTap(at).Code);
            // A shower takes no bottle while the water runs.
            g.Player.Vitals.Hygiene = 10;
            Assert.IsTrue(g.UseFitting("shower", null, at, out _).Ok);
            Assert.AreEqual(7, bag.Count("water_bottle"));
        }

        [Test]
        public void AVesselInTheWornBagIsFilledWhereItLies()
        {
            GameSession g = AtFixture(Start(MainsEnd.AfterTheFall), "loot_sink", out Structure sink);
            Inventory bag = g.Player.Inventory;
            bag.ClearAll();
            Assert.IsTrue(bag.TryAdd("bag_framepack_large_crafted", 1));
            Assert.IsTrue(g.UseItem(0).Ok);
            string canteen = g.Content.Items.All.First(d => FluidRules.CanHold(d, g.Content.Fluid("water")) && d.Fluid.CapacityMl >= 400).Id;
            Assert.IsTrue(bag.TryAdd(canteen, 1, -1, ItemState.Default));
            Assert.IsTrue(g.PutInWornBag(Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).ItemId == canteen)).Ok);
            Assert.AreEqual(0, bag.Count(canteen));
            g.Player.Vitals.Thirst = 100;
            TestSupport.Run(g, 6);
            g.Player.Vitals.Thirst = 100;
            Assert.AreEqual(TapUse.Fill, g.UseOfTap(sink.Position));
            OpResult r = g.UseTap(sink.Position);
            Assert.IsTrue(r.Ok, r.Message);
            ItemStack filled = BagRules.Contents(g.WornBag).Single();
            Assert.AreEqual("water", FluidRules.FluidOf(filled));
            Assert.AreEqual(g.Content.Items.Get(canteen).Fluid.CapacityMl, FluidRules.Contents(filled));
        }

        [Test]
        public void WhenTheTapsAreDryTheReasonNamesThePlace()
        {
            GameSession g = AtFixture(Start(MainsEnd.FromTheStart), "loot_sink", out Structure sink);
            g.Player.Inventory.ClearAll();
            g.Player.Vitals.Hygiene = 30;
            Assert.AreEqual(TapUse.None, g.UseOfTap(sink.Position));
            Assert.IsTrue(g.TapsDry(sink.Position));
            string place = g.Outbreak.PlaceAt(sink.Position.X, sink.Position.Z).Name;
            string dry = $"The taps are dry in {place}. Bring a water bottle or power a nearby water pump.";
            Assert.AreEqual(dry, g.UseTap(sink.Position).Message);
            Assert.AreEqual(dry, g.UseFitting("sink", null, sink.Position, out _).Message);
            Assert.AreEqual($"The power is off in {place}, and the settlement has none.", g.UseFitting("arcade", null, sink.Position, out _).Message);
            g.Player.Inventory.TryAdd("water_bottle", 1);
            Assert.IsTrue(g.UseFitting("sink", null, sink.Position, out _).Ok, "A bottle still does");
            Assert.AreEqual(1, g.Player.Inventory.Count("empty_bottle"));
        }

        [Test]
        public void SocketsWorkInTheCitysBuildingsWhileTheMainsAreOn()
        {
            GameSession g = AtFixture(Start(MainsEnd.AfterTheFall), "loot_sink", out Structure sink);
            Assert.IsFalse(g.SettlementPowered());
            Assert.IsTrue(g.CityPower(sink.Position));
            OpResult r = g.UseFitting("arcade", null, sink.Position, out _);
            Assert.IsTrue(r.Ok, r.Message);
            Vec3 open = g.World.Layout.Ground(g.Outbreak.PlaceAt(Middle.X, Middle.Z).Center.X + 5000, Middle.Z);
            Assert.IsFalse(g.CityPower(open), "Nobody has a socket in a field");
            g.Player.Position = open;
            Assert.AreEqual("This needs power at the settlement.", g.UseFitting("arcade", null, open, out _).Message);
        }

        [Test]
        public void WithoutAnOutbreakTapsAndSocketsAreAsTheyWere()
        {
            GameSession g = AtFixture(Start(MainsEnd.FromTheStart, OutbreakMode.Off), "loot_sink", out Structure sink);
            g.Player.Inventory.ClearAll();
            g.Player.Vitals.Hygiene = 30;
            Assert.AreEqual(1f, g.MainsAt(sink.Position));
            Assert.IsFalse(g.CityPower(sink.Position) || g.CityWater(sink.Position) || g.TapsDry(sink.Position));
            Assert.AreEqual(TapUse.None, g.UseOfTap(sink.Position));
            Assert.AreEqual("Bring a water bottle or power a nearby water pump.", g.UseFitting("sink", null, sink.Position, out _).Message);
            Assert.AreEqual("This needs power at the settlement.", g.UseFitting("arcade", null, sink.Position, out _).Message);
            Structure fridge = g.World.Structures.Values.First(s => ColdStorage.IsHouseFridge(s));
            Assert.IsNull(g.FridgeRuns(fridge));
            TestSupport.Run(g, 2);
            Assert.IsFalse(g.World.TickPhases.ContainsKey("Mains"));
            OpResult begun = g.StartOutbreak(OutbreakMode.FirstDays);
            Assert.IsTrue(begun.Ok, begun.Message);
            Assert.IsTrue(g.TapsDry(sink.Position), "Begun by hand it counts, with the rule the game was made with");
            TestSupport.Run(g, 2);
            Assert.IsTrue(g.World.TickPhases.ContainsKey("Mains"));
        }

        [Test]
        public void HouseFridgesKeepTheirFoodUntilTheLightsGoOut()
        {
            GameSession g = AtFixture(Start(MainsEnd.AfterTheFall), "loot_fridge", out Structure fridge);
            g.Player.Vitals.Thirst = g.Player.Vitals.Hunger = 100;
            string beef = "beef";
            fridge.Storage.ClearAll();
            fridge.Touched = true;
            double made = g.World.Clock.GameHours;
            Assert.IsTrue(fridge.Storage.TryAdd(beef, 1, -1, new ItemState().WithCreated(made)));
            Assert.AreEqual(true, g.FridgeRuns(fridge));
            double Age() => g.World.Clock.GameHours - fridge.Storage.GetSlot(0).State.Created;
            for (int i = 0; i < 40; i++)
            {
                g.World.Clock.Advance(g.World.Clock.SecondsPerGameHour * .1);
                g.Scheduler.Advance(1);
            }
            Assert.AreEqual(1, Age(), .15, "Four hours count as one");
            GameSession loaded = OutbreakTests.Reload(g);
            Assert.AreEqual(fridge.Storage.GetSlot(0).State.Created, loaded.World.Structures[fridge.Id].Storage.GetSlot(0).State.Created, 1e-9);

            OutbreakTimeline.Place place = g.Outbreak.PlaceAt(fridge.Position.X, fridge.Position.Z);
            g.World.Clock.Advance(g.Outbreak.TimeOf(place.DarkAt + 1) - g.Now);
            g.Scheduler.Advance(1);
            Assert.AreEqual(false, g.FridgeRuns(fridge));
            double before = Age();
            for (int i = 0; i < 20; i++)
            {
                g.World.Clock.Advance(g.World.Clock.SecondsPerGameHour * .1);
                g.Scheduler.Advance(1);
            }
            Assert.AreEqual(before + 2, Age(), .05, "Now it is a cupboard");

            // Food found in a fridge nobody has opened: aged a quarter as fast until the power went.
            double plain = g.World.Clock.GameHours - g.LootDate("loot_cabinet", fridge.Position), cold = g.World.Clock.GameHours - g.LootDate("loot_fridge", fridge.Position);
            double on = g.Outbreak.PoweredHours(place, g.Outbreak.TimeOf(place.FallsAt - OutbreakTimeline.EvacuationLead), g.Now);
            Assert.AreEqual(plain - ColdStorage.FridgeKeep * on, cold, .01);
            Assert.Less(cold, plain - 10);
        }

        private static ItemStack Perishable(GameSession g, Structure fridge) => Enumerable.Range(0, fridge.Storage.SlotCount).Select(fridge.Storage.GetSlot)
            .FirstOrDefault(st => !st.IsEmpty && st.State != null && st.State.HasCreated && ColdStorage.Keeps(g.Content.Items.Get(st.ItemId)));

        [Test]
        public void AColdFridgeNobodyOpenedIsPutAwayWithItsStreet()
        {
            GameSession g = OutbreakTests.StandAt(Start(MainsEnd.AfterTheFall), Middle);
            g.World.Settings.SurvivalDrain = 0;
            List<Structure> fridges = Fixtures(g, ColdStorage.HouseFridge).Where(f => Perishable(g, f).ItemId != null).ToList();
            Assert.Greater(fridges.Count, 5);
            Assert.IsTrue(fridges.All(f => !f.Touched));
            Structure opened = fridges[0];
            Assert.IsTrue(opened.Storage.TryRemove(Perishable(g, opened).ItemId, 1));
            Assert.IsTrue(opened.Touched, "Taking something out is somebody's doing");
            Dictionary<EntityId, double> made = fridges.Skip(1).ToDictionary(f => f.Id, f => Perishable(g, f).State.Created);
            for (int i = 0; i < 5; i++)
            {
                g.World.Clock.Advance(g.World.Clock.SecondsPerGameHour * .1);
                TestSupport.Run(g, 1.1, .1);
            }
            foreach (Structure f in fridges.Skip(1))
            {
                Assert.AreEqual(true, g.FridgeRuns(f));
                Assert.Greater(Perishable(g, f).State.Created, made[f.Id], "It keeps its food");
                Assert.IsFalse(f.Touched, "and nobody has been at it: " + f.SeedKey);
            }
            Assert.IsTrue(opened.Touched);

            // Across the country, past everything that is kept around the survivor.
            int before = g.World.Structures.Count, floors = g.World.SeededFloors.Count;
            g.Player.Position = g.World.Layout.Ground(977f, 3617f);
            g.Streaming.Warm(g.Player.Position);
            TestSupport.Run(g, 12, .25);
            List<string> left = g.World.Structures.Values.Where(s => ColdStorage.IsHouseFridge(s) && Vec3.DistanceXZ(s.Position, Middle) < 700).Select(s => s.SeedKey).ToList();
            CollectionAssert.Contains(left, opened.SeedKey);
            string Home(Structure s) => s.SeedKey.Substring(0, s.SeedKey.LastIndexOf(':'));
            foreach (Structure f in fridges.Skip(1).Where(f => Home(f) != Home(opened))) CollectionAssert.DoesNotContain(left, f.SeedKey);
            Assert.Less(g.World.SeededFloors.Count, floors);
            Assert.Greater(before, g.World.Structures.Count);
        }

        [Test]
        public void DriversStopAtDarkSignalsAndTakeTurns()
        {
            GameSession g = Start(MainsEnd.FromTheStart), lit = Start(MainsEnd.AfterTheFall);
            foreach (GameSession s in new[] { g, lit })
            {
                s.Threats.SpawningEnabled = false;
                s.World.Zombies.Clear();
                s.World.Clock.Advance(4 * s.World.Clock.SecondsPerGameHour);
                s.Player.Position = s.World.Layout.Ground(Middle.X, Middle.Z) + new Vec3(0, 100, 0);
            }
            StreetTraffic network = g.Traffic;
            WorldState w = g.World;
            var before = new Dictionary<int, float>();
            int passes = 0, through = 0;
            var roads = new HashSet<int>();
            for (int tick = 0; tick < 4000; tick++)
            {
                before.Clear();
                foreach (StreetTraffic.Car c in network.Cars.Concat(network.NearbyCars)) before[c.Slot] = c.Metres;
                w.Clock.Advance(.1);
                network.Step(.1);
                if (tick == 0) continue;
                Assert.IsTrue(network.MiddleOut);
                foreach (StreetTraffic.Car c in network.Cars.Concat(network.NearbyCars))
                {
                    if (!before.TryGetValue(c.Slot, out float was)) continue;
                    float d = (c.Metres - was + c.Route.Length) % c.Route.Length;
                    if (d < .001f || d > 5) continue;
                    foreach (StreetTraffic.Stop mark in c.Stops)
                    {
                        float gap = (mark.Metres - was + c.Route.Length) % c.Route.Length;
                        if (gap >= d) continue;
                        StreetTraffic.District area = network.Districts[mark.Head.Group];
                        Assert.IsTrue(network.SignalsOut(area));
                        // The line is where the middle of a sedan stops; the nose of anything longer stands at the same place.
                        Assert.Less(gap - FleetRules.Overhang(c.Vehicle.DefId), .13f, "Nobody drives over the line of a dark crossing without stopping");
                        Assert.IsTrue(StreetTraffic.MyTurn(mark.Head.Phase, g.Now + area.Offset));
                        passes++;
                    }
                    if (c.Route.Arm < 0) continue;
                    float line = (c.Route.StopMetres - was + c.Route.Length) % c.Route.Length;
                    if (line >= d) continue;
                    Assert.Less(line - FleetRules.Overhang(c.Vehicle.DefId), .13f);
                    Assert.IsTrue(StreetTraffic.MyTurn(c.Route.Arm, g.Now));
                    roads.Add(c.Route.Arm % 2);
                    through++;
                }
            }
            Assert.Greater(passes, 40, "Traffic still moves");
            Assert.Greater(through, 8);
            Assert.AreEqual(2, roads.Count, "Both roads get their turn");
            for (double t = 0; t < 48; t += .05)
            {
                Assert.IsFalse(StreetTraffic.MyTurn(0, t) && StreetTraffic.MyTurn(1, t));
                if (NorthbridgeJunction.Walk(t) || NorthbridgeJunction.Clearing(t)) Assert.IsFalse(StreetTraffic.MyTurn(0, t) || StreetTraffic.MyTurn(1, t), "The walkers' time stays theirs");
            }
            lit.World.Clock.Advance(.1);
            lit.Traffic.Step(.1);
            Assert.IsFalse(lit.Traffic.MiddleOut, "With power the lamps say who goes");
        }

        [Test]
        public void TheSurvivorIsToldWhenThePowerAndTheWaterOfTheirPlaceGo()
        {
            GameSession g = OutbreakTests.StandAt(Start(MainsEnd.AfterTheFall), Middle);
            OutbreakTimeline.Place place = g.Outbreak.PlaceAt(Middle.X, Middle.Z);
            var changes = new List<MainsChanged>();
            var told = new List<string>();
            using (g.Events.Subscribe<MainsChanged>(changes.Add))
            using (g.Events.Subscribe<Notification>(n => told.Add(n.Message)))
            {
                OutbreakTests.At(g, place.FallsAt + .01);
                for (double h = place.FallsAt; h < place.FallsAt + OutbreakTimeline.FallingHours; h += .05)
                {
                    g.World.Clock.Advance(g.Outbreak.TimeOf(h + .05) - g.Now);
                    g.Scheduler.Advance(1);
                    g.Player.Vitals.Health = 100;
                }
                Assert.GreaterOrEqual(changes.Count(c => !c.On && !c.Water && !c.ForGood), 4, "The cuts of the fall");
                changes.Clear();
                OutbreakTests.At(g, place.DarkAt - .2);
                OutbreakTests.At(g, place.DarkAt + .01);
                Assert.IsTrue(changes.Single().ForGood && !changes.Single().On);
                Assert.IsTrue(told.Any(t => t.StartsWith("The power is off in " + place.Name)), string.Join("|", told));
                // Loaded again, nothing is told twice.
                GameSession again = OutbreakTests.Reload(g);
                var twice = new List<MainsChanged>();
                using (again.Events.Subscribe<MainsChanged>(twice.Add)) TestSupport.Run(again, 3);
                Assert.IsEmpty(twice);
                g.Player.Vitals.Health = 100;
                OutbreakTests.At(g, place.DryAt + .01);
                Assert.IsTrue(told.Contains($"The taps have run dry in {place.Name}."));
            }
        }

        [Test]
        public void ASaveWithoutTheChoiceKeepsTheNormalTime()
        {
            GameSession g = Start(MainsEnd.AfterTheFall);
            var save = SaveSerializer.ParseObject(SaveSerializer.Serialize(g.World, "old", 1));
            var payload = (Newtonsoft.Json.Linq.JObject)save["payload"];
            Assert.IsTrue(((Newtonsoft.Json.Linq.JObject)payload["World"]["Settings"]).Remove("Mains"));
            save["checksum"] = SaveSerializer.Checksum(payload);
            var loaded = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(save.ToString(), TestSupport.Content, new List<string>()));
            CollectionAssert.AreEqual(g.Outbreak.Places.Select(p => p.DarkAt), loaded.Outbreak.Places.Select(p => p.DarkAt));
            CollectionAssert.AreEqual(g.Outbreak.Places.Select(p => p.DryAt), loaded.Outbreak.Places.Select(p => p.DryAt));
        }
    }
}
