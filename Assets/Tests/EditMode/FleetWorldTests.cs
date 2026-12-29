using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Which vehicles stand where: a mix that fits the place, with room round each, and nothing moved in worlds that exist.</summary>
    public sealed class FleetWorldTests
    {
        private const int Seed = 20261107;

        private static WorldLayout _coast;
        private static ChunkContent[,] _chunks;

        /// <summary>The whole coast, generated once for all tests here.</summary>
        private static ChunkContent[,] Coast()
        {
            if (_chunks != null) return _chunks;
            _coast = WorldGenerator.Generate(Seed, 3, WorldGenerator.CurrentBasinParcelRevision, coast: true, northbridge: true, hillside: true);
            var all = new ChunkContent[_coast.ChunksAcross, _coast.ChunksAcross];
            for (int x = 0; x < _coast.ChunksAcross; x++)
                for (int z = 0; z < _coast.ChunksAcross; z++)
                {
                    all[x, z] = new ChunkContent(x, z);
                    _coast.Chunks.Populate(_coast, all[x, z]);
                }
            return _chunks = all;
        }

        private static List<VehicleSeed> Parked() => Coast().Cast<ChunkContent>().SelectMany(c => c.Vehicles).ToList();

        [Test]
        public void SizesWords_AndTanks_AreThoseOfTheContent()
        {
            foreach (VehicleDefinition d in TestSupport.Content.Vehicles.Values)
            {
                Assert.AreEqual(d.SizeX * 0.5f, FleetRules.HalfWidth(d.Id), 0.06f, d.Id);
                Assert.AreEqual(d.SizeZ * 0.5f, FleetRules.HalfLength(d.Id), 0.06f, d.Id);
                Assert.AreEqual(d.FuelCapacity, FleetRules.Tank(d.Id), d.Id);
                Assert.LessOrEqual(FleetRules.HalfWidth(d.Id), FleetRules.WidestHalf);
                Assert.LessOrEqual(FleetRules.HalfLength(d.Id), FleetRules.LongestHalf);
                string written = AddressWords.Shown(FleetRules.Word(d.Id));
                Assert.IsTrue(d.Name.ToLowerInvariant().Contains(written.Split(' ')[0].ToLowerInvariant()), $"{d.Name} is written {written} on its key");
            }
            foreach (FleetQuarter q in Enum.GetValues(typeof(FleetQuarter)))
                foreach (bool driving in new[] { false, true })
                    Assert.AreEqual(100, TestSupport.Content.Vehicles.Keys.Sum(id => FleetRules.Share(q, id, driving)), $"{q} {driving}");
        }

        [Test]
        public void TwoBoxes_Touch_OrDoNot()
        {
            var o = new Vec3(0f, 0f, 0f);
            Assert.IsTrue(FleetRules.Touch(o, 0f, 1f, 2f, new Vec3(1.9f, 0f, 0f), 0f, 1f, 2f));
            Assert.IsFalse(FleetRules.Touch(o, 0f, 1f, 2f, new Vec3(2.1f, 0f, 0f), 0f, 1f, 2f));
            Assert.IsTrue(FleetRules.Touch(o, 0f, 1f, 2f, new Vec3(2.9f, 0f, 0f), 90f, 1f, 2f), "a side against an end");
            Assert.IsFalse(FleetRules.Touch(o, 0f, 1f, 2f, new Vec3(3.1f, 0f, 0f), 90f, 1f, 2f));
            Assert.IsFalse(FleetRules.Touch(o, 0f, 1f, 1f, new Vec3(1.75f, 0f, 1.75f), 45f, 1f, 1f), "corner past a side");
            Assert.IsTrue(FleetRules.Touch(o, 0f, 1f, 1f, new Vec3(1.65f, 0f, 1.65f), 45f, 1f, 1f));
        }

        [Test]
        public void EachPlace_HasItsOwnMix()
        {
            Coast();
            var basin = (BasinWorld)_coast.Chunks;
            ILookup<FleetQuarter, VehicleSeed> by = Parked().ToLookup(v => basin.QuarterAt(v.Position));
            float Share(FleetQuarter q, params string[] kinds) => by[q].Count(v => kinds.Contains(v.DefId)) / (float)by[q].Count();
            foreach (IGrouping<FleetQuarter, VehicleSeed> g in by)
                TestContext.WriteLine($"{g.Key} {g.Count()}: " + string.Join(", ", g.GroupBy(v => v.DefId).OrderByDescending(k => k.Count()).Select(k => $"{k.Key} {k.Count()}")));
            Assert.Greater(Share(FleetQuarter.Homes, "hatchback", "wagon", "sedan"), 0.5f, "small cars and estates among homes");
            Assert.Greater(Share(FleetQuarter.Works, "van", "pickup"), 0.6f, "vans and pickups by the sheds");
            Assert.Greater(Share(FleetQuarter.Station, "taxi"), 0.4f, "taxis at the stations");
            Assert.Greater(Share(FleetQuarter.Country, "pickup", "suv", "atv"), 0.5f, "what gets along in the country");
            Assert.AreEqual(0f, Share(FleetQuarter.Homes, "atv"), "no quad bikes in city streets");
            Assert.Greater(Share(FleetQuarter.Centre, "van"), Share(FleetQuarter.Country, "van"));
            Assert.AreEqual(10, Parked().Select(v => v.DefId).Distinct().Count(), "every kind can be found");
        }

        [Test]
        public void PoliceStations_Hospitals_AndStations_HaveTheirOwn()
        {
            Coast();
            List<VehicleSeed> parked = Parked();
            int stations = 0, hospitals = 0;
            foreach (ChunkContent c in Coast())
                foreach (PropPlacement b in c.Blocks.Where(b => b.Kind == "city_midrise"))
                {
                    var use = (Programme)(b.Variant >> 4);
                    int Near(string kind) => parked.Count(v => v.DefId == kind && Vec3.DistanceXZ(v.Position, b.Position) < 32f);
                    if (use == Programme.PoliceStation)
                    {
                        stations++;
                        Assert.GreaterOrEqual(Near("police"), 2, "at " + b.Position);
                    }
                    else if (use == Programme.Hospital)
                    {
                        hospitals++;
                        Assert.GreaterOrEqual(Near("ambulance"), 1, "at " + b.Position);
                    }
                }
            Assert.AreEqual(2, stations);
            Assert.AreEqual(2, hospitals);
            // Whoever arrives finds what stands there: it would not be made beside them.
            foreach (TransitStop stop in ((BasinWorld)_coast.Chunks).Stops)
                foreach (VehicleSeed v in parked.Where(v => v.Key.StartsWith(BasinWorld.ServicePrefix, StringComparison.Ordinal)))
                    Assert.Greater(Vec3.DistanceXZ(v.Position, stop.Arrival), FleetRules.HalfLength(v.DefId) + FleetRules.ClearOfSurvivor, $"{v.Key} where passengers arrive");
            // No rank in the corner of the big junction, where the lights are.
            Assert.IsEmpty(parked.Where(v => v.Key.StartsWith(BasinWorld.ServicePrefix + "Bus", StringComparison.Ordinal) && Vec3.DistanceXZ(v.Position, NorthbridgeJunction.Centre) < 38f).Select(v => v.Key));
            foreach (TransitStop s in ((BasinWorld)_coast.Chunks).Stops.Where(s => s.Mode == "Rail"))
            {
                // Two of them, one behind the other on the same side of the road.
                VehicleSeed[] rank = parked.Where(v => v.Key.StartsWith($"{BasinWorld.ServicePrefix}Rail:{s.Name}:", StringComparison.Ordinal)).ToArray();
                Assert.AreEqual(2, rank.Length, "taxis at " + s.Name);
                Assert.Less(Vec3.DistanceXZ(rank[0].Position, s.Position), 60f, s.Name);
                Assert.That(Vec3.DistanceXZ(rank[0].Position, rank[1].Position), Is.InRange(5f, 13f), s.Name);
                Assert.AreEqual(rank[0].Yaw, rank[1].Yaw, 0.1f, s.Name);
            }
            // Nobody parks a police car or an ambulance anywhere else.
            foreach (VehicleSeed v in parked.Where(v => v.DefId == "police" || v.DefId == "ambulance"))
                StringAssert.StartsWith(BasinWorld.ServicePrefix, v.Key);
        }

        [Test]
        public void TaxisWait_OnAsphalt_BesideARoad()
        {
            Coast();
            var world = (BasinWorld)_coast.Chunks;
            List<RoadPath> roads = _coast.Roads.Take(_coast.FixedRoadCount).Where(r => !r.Rail).ToList();
            PropPlacement[] stands = Coast().Cast<ChunkContent>().SelectMany(c => c.Props).Where(p => p.Kind == BasinWorld.RankKind).ToArray();
            int cabs = 0;
            foreach (VehicleSeed v in Parked().Where(v => v.DefId == "taxi" && world.Stops.Any(s => v.Key.StartsWith($"{BasinWorld.ServicePrefix}{s.Mode}:{s.Name}:", StringComparison.Ordinal))))
            {
                cabs++;
                float edge = roads.Min(r => WorldLayout.DistanceToSegmentXZ(v.Position.X, v.Position.Z, r.Points[0], r.Points[1], out _) - r.Width * 0.5f);
                Assert.That(edge, Is.InRange(1f, 7.1f), $"{v.Key} is {edge:0.0} m from a road");
                // All four corners on the asphalt, that of the one behind it included, which reaches as far as the pavement.
                bool On(Vec3 p) => stands.Any(s =>
                {
                    Vec3 q = WorldGenerator.Rotate(p - s.Position, -s.Yaw);
                    return Math.Abs(q.X) <= s.Size.X * 0.5f && Math.Abs(q.Z) <= s.Size.Z * 0.5f;
                });
                float wide = FleetRules.HalfWidth("taxi"), half = FleetRules.HalfLength("taxi");
                for (int i = 0; i < 4; i++)
                {
                    Vec3 corner = v.Position + WorldGenerator.Rotate(new Vec3(i % 2 == 0 ? wide : -wide, 0f, i < 2 ? half : -half), v.Yaw);
                    float pavement = roads.Where(r => r.HasPavements).Select(r => new StreetSegment(r, r.Points[0], r.Points[1])).Min(s => s.Edge(corner.X, corner.Z) - s.Pavement);
                    Assert.IsTrue(On(corner) || pavement < 0.1f, $"{v.Key}, corner {i}");
                }
            }
            Assert.Greater(cabs, 20);
            Assert.AreEqual(0, stands.Count(s => s.Size.Y > 0f), "Nothing stands there");
        }

        [Test]
        public void EveryTrackThatStops_EndsAtABufferStop_ThatNothingRunsInto()
        {
            Coast();
            var world = (BasinWorld)_coast.Chunks;
            List<RoadPath> roads = _coast.Roads.Take(_coast.FixedRoadCount).ToList(), rails = roads.Where(r => r.Rail && Vec3.DistanceXZ(r.Points[0], r.Points[1]) > 0.1f).ToList();
            var loose = new List<(Vec3 End, Vec3 Before)>();
            foreach (RoadPath r in rails)
                for (int i = 0; i < 2; i++)
                {
                    Vec3 end = r.Points[i];
                    if (!rails.Any(o => o != r && WorldLayout.DistanceToSegmentXZ(end.X, end.Z, o.Points[0], o.Points[1], out _) < 0.6f)) loose.Add((end, r.Points[1 - i]));
                }
            Assert.AreEqual(10, loose.Count);
            Assert.AreEqual(loose.Count, Coast().Cast<ChunkContent>().Sum(c => c.Props.Count(p => p.Kind == BasinWorld.RailEndKind)), "One for each, and none on a track that goes on");
            foreach ((Vec3 end, Vec3 before) in loose)
            {
                ChunkContent c = _chunks[WorldLayout.ChunkOf(end.X), WorldLayout.ChunkOf(end.Z)];
                PropPlacement stop = c.Props.Single(p => p.Kind == BasinWorld.RailEndKind && Vec3.DistanceXZ(p.Position, end) < 0.05f);
                Assert.Less(c.Props.FindLastIndex(p => p.Kind != BasinWorld.RailEndKind && p.Kind != BasinWorld.LaneEndKind), c.Props.IndexOf(stop), "After all that stood there already");
                Vec3 away = WorldGenerator.Rotate(new Vec3(0f, 0f, 1f), stop.Yaw), on = (end - before).Normalized;
                Assert.Greater(away.X * on.X + away.Z * on.Z, 0.999f, "It faces away from the track at " + end);
                for (float beyond = 0f; beyond <= 1.4f; beyond += 0.2f)
                {
                    Vec3 p = end + away * beyond;
                    Assert.IsFalse(roads.Any(r => !r.Rail && WorldLayout.DistanceToSegmentXZ(p.X, p.Z, r.Points[0], r.Points[1], out _) < r.Width * 0.5f + 0.3f), "A road runs over the one at " + end);
                }
                foreach (VehicleSeed v in Parked().Where(v => Vec3.DistanceXZ(v.Position, end) < 12f))
                    Assert.IsFalse(FleetRules.Touch(v.Position, v.Yaw, FleetRules.HalfWidth(v.DefId), FleetRules.HalfLength(v.DefId), end, stop.Yaw, 1.7f, 1.5f), v.Key);
                foreach (TransitLine line in world.Lines.Where(l => l.From.Mode == "Rail"))
                {
                    VehicleState car = line.CreateVehicle();
                    for (int i = 0; i <= line.HalfPeriod * 2; i++)
                    {
                        line.Locate(i, car);
                        Assert.IsFalse(Vec3.DistanceXZ(car.Position, end) < 12f && FleetRules.Touch(car.Position, car.Yaw, 1.4f, 6.5f, end, stop.Yaw, 1.3f, 1.4f), $"{line.Key} at {i} s runs into the one at {end}");
                    }
                }
            }
        }

        [Test]
        public void Barns_HaveTheVehiclesOfTheCountry_AndWorkshopsThoseOfATrade()
        {
            Coast();
            var world = (BasinWorld)_coast.Chunks;
            List<VehicleSeed> own = Parked().Where(v => v.Key.StartsWith(BasinWorld.ServicePrefix, StringComparison.Ordinal)).ToList();
            int barns = 0, used = 0, shops = 0;
            foreach (PropPlacement shed in Coast().Cast<ChunkContent>().SelectMany(c => c.Blocks).Where(b => b.Kind == "city_shed"))
            {
                bool barn = world.QuarterAt(shed.Position) == FleetQuarter.Country;
                if (barn) barns++;
                string site = $"{BasinWorld.ServicePrefix}{(int)shed.Position.X}:{(int)shed.Position.Z}:";
                foreach (VehicleSeed v in own.Where(v => v.Key.StartsWith(site, StringComparison.Ordinal)))
                {
                    if (barn) used++;
                    else shops++;
                    string[] fits = barn ? new[] { "pickup", "suv", "atv" } : new[] { "van", "pickup" };
                    CollectionAssert.Contains(fits, v.DefId, $"{v.Key} at a {(barn ? "barn" : "workshop")}");
                }
            }
            TestContext.WriteLine($"{barns} barns with {used} vehicles, {shops} at workshops");
            Assert.Greater(barns, 10, "sheds that stand alone in the fields");
            Assert.That(used, Is.InRange(barns / 5, barns * 3 / 4), "some of them have one");
            Assert.Greater(shops, 20);
        }

        [Test]
        public void NothingParked_StandsInAWall_ATree_ADoorway_OrAnotherVehicle()
        {
            Coast();
            List<VehicleSeed> parked = Parked();
            Assert.AreEqual(parked.Count, parked.Select(v => v.Key).Distinct().Count());
            var bad = new List<string>();
            foreach (VehicleSeed v in parked)
            {
                float wide = FleetRules.HalfWidth(v.DefId), half = FleetRules.HalfLength(v.DefId);
                bool Holds(Vec3 p, float radius)
                {
                    Vec3 local = WorldGenerator.Rotate(p - v.Position, -v.Yaw);
                    return Math.Abs(local.X) < wide + radius && Math.Abs(local.Z) < half + radius;
                }
                foreach (VehicleSeed o in parked)
                    if (o != v && Vec3.DistanceXZ(o.Position, v.Position) < 8f &&
                        FleetRules.Touch(v.Position, v.Yaw, wide, half, o.Position, o.Yaw, FleetRules.HalfWidth(o.DefId), FleetRules.HalfLength(o.DefId))) bad.Add($"{v.Key} {v.DefId} in {o.Key} {o.DefId}");
                int cx = WorldLayout.ChunkOf(v.Position.X), cz = WorldLayout.ChunkOf(v.Position.Z);
                for (int x = Math.Max(0, cx - 1); x <= Math.Min(_coast.ChunksAcross - 1, cx + 1); x++)
                    for (int z = Math.Max(0, cz - 1); z <= Math.Min(_coast.ChunksAcross - 1, cz + 1); z++)
                    {
                        ChunkContent c = _chunks[x, z];
                        foreach (PropPlacement b in c.Blocks)
                            if (Vec3.DistanceXZ(b.Position, v.Position) < 60f)
                            {
                                if (FleetRules.Touch(v.Position, v.Yaw, wide, half, b.Position, b.Yaw, b.Size.X * 0.5f, b.Size.Z * 0.5f)) bad.Add($"{v.Key} {v.DefId} in a {b.Kind}");
                                Vec3 step = b.Position + WorldGenerator.Rotate(new Vec3(0f, 0f, b.Size.Z * 0.5f + 0.8f), b.Yaw);
                                if (Holds(step, 0.5f)) bad.Add($"{v.Key} {v.DefId} before the door of a {b.Kind}");
                                // The doors are where the building has them, and nothing stands before one.
                                if (!BuildingPlans.IsCityBlock(b.Kind)) continue;
                                foreach (float door in BuildingPlans.FrontOf(b).Doors)
                                    for (float out1 = 0.5f; out1 < 4.6f; out1 += 1f)
                                        if (Holds(b.Position + WorldGenerator.Rotate(new Vec3(door, 0f, b.Size.Z * 0.5f + out1), b.Yaw), 0.5f)) bad.Add($"{v.Key} {v.DefId} before a door of a {b.Kind}, {out1:0.0} m out");
                            }
                        foreach ((Vec3 point, float _, ChunkContent.Kerb kerb) in c.StreetSides)
                            if (Holds(point, 0.25f)) bad.Add($"{v.Key} {v.DefId} in a {kerb}");
                        foreach ((Vec3 point, float _) in c.TownLamps)
                            if (Holds(point, 0.15f)) bad.Add($"{v.Key} {v.DefId} in a lamp");
                        foreach (NodeSeed n in c.Nodes)
                            if (n.DefId != "plant_fiber" && Holds(n.Position, 0.3f)) bad.Add($"{v.Key} {v.DefId} in a {n.DefId}");
                        foreach (FixtureSeed f in c.Fixtures)
                            if (Holds(f.Position, 0.4f)) bad.Add($"{v.Key} {v.DefId} in a {f.DefId}");
                        foreach (SurvivorSeed s in c.Survivors)
                            if (Holds(s.Position, 0.3f)) bad.Add($"{v.Key} {v.DefId} on {s.Name}");
                    }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad.Take(20)));
        }

        [Test]
        public void TheOldDraw_StillSaysWhereTheyStand_AndInWhatState()
        {
            // Taken from the generator as it was when there were three kinds: place, heading, paint, engine, body, tyres, battery.
            Dictionary<string, VehicleSeed> coast = Parked().ToDictionary(v => v.Key);
            var basin = new Dictionary<string, VehicleSeed>();
            WorldLayout old = WorldGenerator.Generate(Seed, 3);
            foreach ((int x, int z) in new[] { (75, 66), (75, 62), (84, 63), (83, 63), (84, 64), (83, 64) })
            {
                var c = new ChunkContent(x, z);
                old.Chunks.Populate(old, c);
                foreach (VehicleSeed v in c.Vehicles) basin[v.Key] = v;
            }
            void Is(Dictionary<string, VehicleSeed> all, string key, float x, float z, float yaw, int paint, float engine, float body, float tyres, float battery)
            {
                VehicleSeed v = all[key];
                Assert.Less(Vec3.DistanceXZ(new Vec3(x, 0f, z), v.Position), 0.02f, key);
                Assert.AreEqual(yaw, v.Yaw, 0.05f, key);
                Assert.AreEqual(paint, v.Paint, key);
                Assert.AreEqual(engine, v.Engine, 0.01f, key);
                Assert.AreEqual(body, v.Body, 0.01f, key);
                Assert.AreEqual(tyres, v.Tyres, 0.01f, key);
                Assert.AreEqual(battery, v.Battery, 0.01f, key);
            }
            Is(coast, "vehicle:coast:0:3:0", 194.530f, 2015.171f, 149.841f, 2, 60.021f, 82.878f, 44.005f, 28.482f);
            Is(coast, "vehicle:coast:8:11:0", 4463.145f, 5906.922f, 80.195f, 1, 90.886f, 45.794f, 94.736f, 25.293f);
            Is(coast, "vehicle:coast:19:19:1", 10191.070f, 9935.721f, 44.835f, 3, 81.721f, 78.527f, 57.568f, 22.239f);
            Is(coast, "vehicle:ward:1172:7648", 1175.465f, 7647.382f, 32.479f, 2, 45.232f, 61.793f, 76.732f, 25.512f);
            Is(coast, "vehicle:ward:2155:6574", 2154.038f, 6570.438f, 110.812f, 1, 92.000f, 71.148f, 76.798f, 77.097f);
            Is(basin, "vehicle:city:296:398", 38798.590f, 34090.100f, 12.315f, 1, 49.536f, 52.740f, 60.781f, 69.631f);
            Is(basin, "vehicle:park:301:376", 38721.580f, 31808.020f, 23.539f, 2, 47.671f, 51.218f, 28.419f, 33.705f);
            Is(basin, "vehicle:park:339:393", 42991.200f, 32652.420f, 20.535f, 2, 91.845f, 42.048f, 29.740f, 80.407f);
            Assert.AreEqual(142, coast.Keys.Count(k => k.StartsWith("vehicle:coast:")));
            Assert.AreEqual(78, coast.Keys.Count(k => k.StartsWith("vehicle:ward:")));
            // Each names itself on its key by what it is, and never holds more than its tank.
            foreach (VehicleSeed v in coast.Values)
            {
                StringAssert.Contains(FleetRules.Word(v.DefId), v.LockId.ToLowerInvariant(), v.Key);
                Assert.LessOrEqual(v.Fuel, FleetRules.Tank(v.DefId), v.Key);
                Assert.IsFalse(v.Locked && (v.KeyInIgnition || v.KeyInGlovebox), v.Key);
                Assert.IsTrue(v.LootTable == "" ? v.DefId == "atv" : TestSupport.Content.LootTables.ContainsKey(v.LootTable), v.Key);
            }
        }

        [Test]
        public void TheValleyAndTheRegion_KeepTheirThreeKinds_AndWhatIsInThem()
        {
            foreach (int version in new[] { 1, 2 })
            {
                List<VehicleSeed> all = WorldGenerator.Generate(Seed, version).Vehicles;
                Assert.IsNotEmpty(all);
                foreach (VehicleSeed v in all)
                {
                    CollectionAssert.Contains(new[] { "sedan", "pickup", "atv" }, v.DefId, v.Key);
                    Assert.AreEqual("", v.LootTable, v.Key);
                }
            }
            VehicleSeed first = WorldGenerator.Generate(Seed, 2).Vehicles.Single(v => v.Key == "vehicle:parked:23:10");
            Assert.AreEqual("atv", first.DefId);
            Assert.AreEqual("Millbrook quad bike · BC-8730", first.LockId);
            // The same land inside the basin has the same vehicles on it.
            WorldLayout basin = WorldGenerator.Generate(Seed, 3);
            var chunk = new ChunkContent(2, 0);
            basin.Chunks.Populate(basin, chunk);
            VehicleSeed again = chunk.Vehicles.Single(v => v.Key == "vehicle:parked:23:10");
            Assert.AreEqual("atv", again.DefId);
            Assert.AreEqual("", again.LootTable);
        }

        private static GameSession CoastGame(Vec3 at, OutbreakMode mode = OutbreakMode.Off)
        {
            GameSettings settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            settings.Outbreak = mode;
            GameSession g = NewGameFactory.Create(TestSupport.Content, Seed, settings);
            g.Player.Position = g.World.Layout.Ground(at.X, at.Z);
            g.Streaming.Warm(g.Player.Position);
            return g;
        }

        private static int Count(Inventory inv) => Enumerable.Range(0, inv.SlotCount).Sum(i => inv.GetSlot(i).Quantity);

        /// <summary>The world as it is saved, without the moment of saving.</summary>
        private static string Body(WorldState w) => SaveSerializer.ParseObject(SaveSerializer.Serialize(w, "fleet", 0))["payload"]["World"].ToString();

        private static WorldState Reload(WorldState w) => SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "fleet", 0), TestSupport.Content, null);

        [Test]
        public void AnOldSave_KeepsItsVehicles_AndGetsTheNewOnesWhereThereIsRoom()
        {
            // The police station of Northbridge, visited in a game from before there were police cars.
            var station = new Vec3(1309f, 0f, 6771f);
            GameSession g = CoastGame(station + new Vec3(60f, 0f, 60f));
            VehicleState[] cruisers = g.World.Vehicles.Values.Where(v => v.DefId == "police").OrderBy(v => v.SeedKey, StringComparer.Ordinal).ToArray();
            Assert.GreaterOrEqual(cruisers.Length, 2);
            foreach (VehicleState v in g.World.Vehicles.Values.Where(v => v.SeedKey.StartsWith(BasinWorld.ServicePrefix)).ToArray()) g.World.Vehicles.Remove(v.Id);
            VehicleState[] old = g.World.Vehicles.Values.Where(v => v.SeedKey.StartsWith("vehicle:ward:")).ToArray();
            Assert.Greater(old.Length, 3);
            foreach (VehicleState v in old)
            {
                v.DefId = v.Paint % 2 == 0 ? "sedan" : "pickup";
                v.LockId = "Northbridge " + v.DefId + " · AB-1234";
                v.Storage.ClearAll();
                v.Storage.TryAdd("planks", 2);
            }
            // One was driven away, and something was built where the first cruiser would stand.
            old[0].Position += new Vec3(3f, 0f, 1f);
            Afterfall.Domain.Construction.Structure crate = TestSupport.Build(g.World, "storage_crate", cruisers[0].Position);
            crate.PlayerBuilt = true;

            WorldState loaded = Reload(g.World);
            var resumed = new GameSession(TestSupport.Content, loaded);
            resumed.Streaming.Warm(loaded.Player.Position);
            // 85 m from the station nothing comes out of the air; it is there when the survivor comes back.
            Assert.IsFalse(loaded.Vehicles.Values.Any(v => cruisers.Any(c => c.SeedKey == v.SeedKey)));
            GoTo(resumed, station + new Vec3(300f, 0f, 0f));
            foreach (VehicleState v in old)
            {
                VehicleState now = loaded.Vehicles[v.Id];
                Assert.AreEqual(v.DefId, now.DefId);
                Assert.AreEqual(v.LockId, now.LockId);
                Assert.AreEqual(v.Paint, now.Paint);
                Assert.Less(Vec3.Distance(v.Position, now.Position), 0.001f);
                Assert.AreEqual(2, Count(now.Storage));
                Assert.IsEmpty(now.Fitted);
            }
            Assert.IsFalse(loaded.Vehicles.Values.Any(v => v.SeedKey == cruisers[0].SeedKey), "not on top of what was built there");
            VehicleState came = loaded.Vehicles.Values.Single(v => v.SeedKey == cruisers[1].SeedKey);
            Assert.AreEqual("police", came.DefId);
            Assert.AreEqual(1, loaded.Vehicles.Values.Count(v => v.SeedKey == old[1].SeedKey));

            // Once there it is saved like any other: another load and another save change nothing, to the letter.
            WorldState twice = Reload(loaded);
            Assert.AreEqual(Body(loaded), Body(twice));
            new GameSession(TestSupport.Content, twice).Streaming.Warm(twice.Player.Position);
            Assert.AreEqual(Vehicles(loaded), Vehicles(twice));
            Assert.AreEqual(Count(came.Storage), Count(twice.Vehicles[came.Id].Storage));
        }

        private static void GoTo(GameSession g, Vec3 at)
        {
            g.Player.Position = g.World.Layout.Ground(at.X, at.Z);
            g.Streaming.Warm(g.Player.Position);
        }

        [Test]
        public void AVehicleThatWasHeldBack_ComesOnceTheSurvivorIsAway_LoadedOrNot()
        {
            var station = new Vec3(1309f, 0f, 6771f);
            GameSession g = CoastGame(station + new Vec3(300f, 0f, 0f));
            VehicleState[] own = g.World.Vehicles.Values.Where(v => v.SeedKey.StartsWith(BasinWorld.ServicePrefix)).ToArray();
            VehicleState cruiser = own.Where(v => v.DefId == "police").OrderBy(v => v.SeedKey, StringComparer.Ordinal).First();
            foreach (VehicleState v in own) g.World.Vehicles.Remove(v.Id);
            // An older save, made in front of the police station, with somebody's car where the cruiser belongs.
            g.Player.Position = g.World.Layout.Ground(cruiser.Position.X + 4f, cruiser.Position.Z);
            VehicleState guest = VehicleService.Create(g.World, g.Content, g.Content.Vehicle("sedan"), cruiser.Position, cruiser.Yaw);
            g.World.AddVehicle(guest);
            var played = new GameSession(TestSupport.Content, Reload(g.World));
            bool There(GameSession s) => s.World.Vehicles.Values.Any(v => v.SeedKey == cruiser.SeedKey);
            string Known(GameSession s) => string.Join("\n", s.World.Vehicles.Values.Select(v => v.SeedKey + " " + v.DefId + " " + v.Position).OrderBy(t => t, StringComparer.Ordinal));
            played.Streaming.Warm(played.Player.Position);
            Assert.IsFalse(There(played), "beside the survivor");
            foreach (Vec3 at in new[] { station + new Vec3(0f, 0f, 100f), station + new Vec3(0f, 0f, 300f) })
            {
                GoTo(played, at);
                Assert.IsFalse(There(played), "in sight, or in the way of the other car");
            }
            played.World.Vehicles[guest.Id].Position += new Vec3(30f, 0f, 30f);
            GoTo(played, station + new Vec3(0f, 0f, 100f));
            Assert.IsFalse(There(played), "in sight");
            var loaded = new GameSession(TestSupport.Content, Reload(played.World));
            loaded.Streaming.Warm(loaded.Player.Position);
            Assert.AreEqual(Known(played), Known(loaded), "a loaded game has no more than the one played on");
            foreach (GameSession s in new[] { played, loaded })
            {
                GoTo(s, station + new Vec3(0f, 0f, 300f));
                Assert.IsTrue(There(s), "out of sight, and its place is free");
                GoTo(s, station);
                Assert.IsTrue(There(s));
            }
            Assert.AreEqual(Known(played), Known(loaded));
        }

        [Test]
        public void AVehicleOfABuilding_IsNotMadeInsideABurntOutCar()
        {
            var station = new Vec3(1309f, 0f, 6771f);
            GameSession g = CoastGame(station + new Vec3(300f, 0f, 0f));
            VehicleState[] own = g.World.Vehicles.Values.Where(v => v.SeedKey.StartsWith(BasinWorld.ServicePrefix)).ToArray();
            VehicleState cruiser = own.Where(v => v.DefId == "police").OrderBy(v => v.SeedKey, StringComparer.Ordinal).First();
            foreach (VehicleState v in own) g.World.Vehicles.Remove(v.Id);
            // A save from before there were police cars, with the street fallen and a car burnt out where the cruiser belongs.
            Vec3 at = cruiser.Position + new Vec3(1.7f, 0f, 0f);
            string key = $"c{WorldLayout.ChunkOf(at.X)}_{WorldLayout.ChunkOf(at.Z)}{OutbreakState.WreckMark}7";
            g.World.AddNode(new ResourceNodeState { Id = g.World.Ids.Allocate(), DefId = "wreck_car", Position = at, Yaw = cruiser.Yaw + 20f, Scale = 1f, RemainingHarvests = g.Content.Node("wreck_car").Harvests, SeedKey = key });
            var played = new GameSession(TestSupport.Content, Reload(g.World));
            bool There() => played.World.Vehicles.Values.Any(v => v.SeedKey == cruiser.SeedKey);
            GoTo(played, station + new Vec3(0f, 0f, 300f));
            Assert.IsTrue(played.World.HasNodeKey(key));
            Assert.IsFalse(There(), "the wreck stands there");
            Assert.IsTrue(played.World.Vehicles.Values.Any(v => v.DefId == "police"), "the other place is free");
            played.World.RemoveNode(played.World.ResourceNodes.Values.Single(n => n.SeedKey == key).Id);
            GoTo(played, station + new Vec3(0f, 0f, 300f));
            Assert.IsTrue(There(), "once it is gone");
        }

        /// <summary>The vehicles as they are saved: kind, place, paint, state and everything in them.</summary>
        private static string Vehicles(WorldState w) => SaveSerializer.ParseObject(SaveSerializer.Serialize(w, "fleet", 0))["payload"]["World"]["Vehicles"].ToString();

        [Test]
        public void ASaveOfEveryWorldVersion_KeepsItsVehicles_ToTheLetter()
        {
            foreach ((int version, string content) in new[] { (1, ""), (2, ""), (3, ""), (3, GameSettings.NorthbridgeContent), (3, GameSettings.HillsideContent) })
            {
                string name = $"version {version}, contents {content}";
                GameSettings settings = GameSettings.FromPreset(DifficultyPreset.Survival);
                settings.WorldVersion = version;
                settings.BasinContent = content;
                GameSession g = NewGameFactory.Create(TestSupport.Content, Seed, settings);
                if (content != "") g.Player.Position = g.World.Layout.Ground(1309f, 6900f);
                g.Streaming?.Warm(g.Player.Position);
                Assert.Greater(g.World.Vehicles.Count, 0, name);
                if (content == "")
                    foreach (VehicleState v in g.World.Vehicles.Values)
                        CollectionAssert.Contains(new[] { "sedan", "pickup", "atv" }, v.DefId, $"{name}: {v.SeedKey}");

                // One of them has been used.
                VehicleState mine = g.World.Vehicles.Values.OrderBy(v => v.SeedKey, StringComparer.Ordinal).First();
                mine.Position += new Vec3(2f, 0f, 3f);
                mine.Paint = 7;
                mine.Storage.TryAdd("planks", 2);
                string before = Vehicles(g.World), body = Body(g.World);

                WorldState loaded = Reload(g.World);
                Assert.AreEqual(body, Body(loaded), name + ": saved, loaded and saved again");
                var resumed = new GameSession(TestSupport.Content, loaded);
                resumed.Streaming?.Warm(loaded.Player.Position);
                Assert.AreEqual(before, Vehicles(loaded), name + ": after the game has gone on");
                TestContext.WriteLine($"{name}: {loaded.Vehicles.Count} vehicles, {string.Join(", ", loaded.Vehicles.Values.GroupBy(v => v.DefId).OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + " " + k.Count()))}");
            }
        }

        [Test]
        public void ANewWorld_HasTheSameVehiclesAndLoads_EachTime()
        {
            var at = new Vec3(1823f, 0f, 6925f);
            string Line(WorldState w) => string.Join("\n", w.Vehicles.Values.OrderBy(v => v.SeedKey, StringComparer.Ordinal).Select(v =>
                $"{v.SeedKey} {v.DefId} {v.Position} {v.Paint} {v.Locked} {v.LockId} " + string.Join(",", Enumerable.Range(0, v.Storage.SlotCount).Select(i => v.Storage.GetSlot(i)).Where(x => !x.IsEmpty).Select(x => x.ItemId + x.Quantity))));
            string first = Line(CoastGame(at + new Vec3(40f, 0f, 40f)).World);
            StringAssert.Contains("ambulance", first);
            Assert.AreEqual(first, Line(CoastGame(at + new Vec3(40f, 0f, 40f)).World));
        }

        [Test]
        public void ThePeopleOfAKnownSeed_AreWhoTheyWereBeforeThereWereSoManyVehicles()
        {
            // Taken from the game as it was with three kinds: looks, voices and habits follow from the ids.
            void Are(GameSession g, params (string Key, long Id)[] was)
            {
                Dictionary<string, long> now = g.World.Colonists.Values.Where(c => c.SeedKey != "").ToDictionary(c => c.SeedKey, c => c.Id.Value);
                foreach ((string key, long id) in was) Assert.AreEqual(id, now[key], key);
                CollectionAssert.IsSubsetOf(new long[] { 1047, 1048, 1049 }, g.World.Zombies.Keys.Select(k => k.Value));
                foreach (VehicleState v in g.World.Vehicles.Values)
                    Assert.AreEqual(v.SeedKey.StartsWith(BasinWorld.ServicePrefix, StringComparison.Ordinal), IdAllocator.IsKeyed(v.Id), v.SeedKey);
                Assert.IsEmpty(SaveValidator.Validate(g.World));
                Assert.AreEqual(g.World.Ids.NextValue, Reload(g.World).Ids.NextValue, "and what is made next goes on counting");
            }
            Are(CoastGame(new Vec3(1823f, 0f, 6925f)), ("survivor:cross:0", 1545), ("survivor:cross:3", 1551), ("survivor:market:1383:6965", 1541), ("survivor:market:1340:6950", 1543),
                ("survivor:walk:111645:681620", 1589), ("survivor:walk:114600:685944", 1593));
            Are(CoastGame(new Vec3(1309f, 0f, 6771f)), ("survivor:cross:0", 1188), ("survivor:cross:3", 1194), ("survivor:market:1459:7060", 1176), ("survivor:market:1340:6950", 1186),
                ("survivor:market:851:7054", 1578), ("survivor:market:851:7072", 1582));

            // Each has ids of its own.
            string[] keys = Parked().Select(v => v.Key).ToArray();
            Assert.AreEqual(keys.Length * 3, keys.SelectMany(k => Enumerable.Range(0, 3).Select(i => IdAllocator.Keyed(k, i).Value)).Distinct().Count());
        }

        /// <summary>The perishable food in a world's vehicles, with where it is and since when it has aged (game hours).</summary>
        private static List<(VehicleState In, double Since, Freshness Now)> FoodIn(GameSession g)
        {
            var food = new List<(VehicleState, double, Freshness)>();
            foreach (VehicleState v in g.World.Vehicles.Values)
                foreach (Inventory box in new[] { v.Storage, v.Glovebox })
                    for (int i = 0; box != null && i < box.SlotCount; i++)
                    {
                        ItemStack stack = box.GetSlot(i);
                        ItemDefinition def = stack.IsEmpty ? null : g.Content.Items.Get(stack.ItemId);
                        if (def?.Food != null && def.Food.Perishable) food.Add((v, stack.State.Created, FoodRules.FreshnessOf(def, stack.State, g.World.Clock.GameHours)));
                    }
            return food;
        }

        [Test]
        public void FoodInAVehicle_IsAsOldAsThatInTheHousesBesideIt()
        {
            // Three weeks after everybody left.
            GameSession g = CoastGame(new Vec3(1309f, 0f, 6771f), OutbreakMode.WeeksLater);
            List<(VehicleState In, double Since, Freshness Now)> food = FoodIn(g);
            TestContext.WriteLine(string.Join("\n", food.Select(f => $"{f.In.SeedKey} {f.In.DefId}: since {f.Since:0} h, {f.Now}")));
            Assert.Greater(food.Count, 4);
            foreach ((VehicleState v, double since, Freshness _) in food)
            {
                Assert.AreEqual(g.LootDate(v.Position), since, 0.01, v.SeedKey);
                Assert.Greater(g.World.Clock.GameHours - since, 24 * 10, v.SeedKey);
            }
            Assert.IsTrue(food.Any(f => f.Now == Freshness.Rotten));

            // The same for those that a chunk seen in an older save gets later.
            string[] before = food.Where(f => f.In.SeedKey.StartsWith(BasinWorld.ServicePrefix, StringComparison.Ordinal)).Select(f => f.In.SeedKey + f.Since.ToString("0.0")).OrderBy(t => t, StringComparer.Ordinal).ToArray();
            Assert.IsNotEmpty(before);
            foreach (VehicleState v in g.World.Vehicles.Values.Where(v => v.SeedKey.StartsWith(BasinWorld.ServicePrefix)).ToArray()) g.World.Vehicles.Remove(v.Id);
            var resumed = new GameSession(TestSupport.Content, Reload(g.World));
            foreach (float away in new[] { 280f, -280f }) GoTo(resumed, new Vec3(1309f + away, 0f, 6771f));
            CollectionAssert.IsSubsetOf(before, FoodIn(resumed).Where(f => f.In.SeedKey.StartsWith(BasinWorld.ServicePrefix, StringComparison.Ordinal)).Select(f => f.In.SeedKey + f.Since.ToString("0.0")).OrderBy(t => t, StringComparer.Ordinal).ToArray());

            // Where everybody still lives it was bought today.
            GameSession calm = CoastGame(new Vec3(1309f, 0f, 6771f), OutbreakMode.FirstDays);
            food = FoodIn(calm);
            Assert.Greater(food.Count, 4);
            Assert.IsTrue(food.All(f => f.Now == Freshness.Fresh && Math.Abs(f.Since - calm.World.Clock.GameHours) < 0.01));
        }

        [Test]
        public void EachLoad_IsWorthTheTrip_AndNoMore()
        {
            GameSession s = TestSupport.NewSession(5540);
            float Of(string def, string table, Func<Inventory, bool> has)
            {
                const int cars = 400;
                int n = 0;
                for (int i = 0; i < cars; i++)
                {
                    VehicleState v = VehicleService.Create(s.World, s.Content, s.Content.Vehicle(def), s.Player.Position, 0f);
                    v.SeedKey = $"test:{def}:{i}";
                    VehicleLoot.Load(s.World, s.Content, v, table);
                    Assert.LessOrEqual(v.Storage.TotalWeight, v.Storage.MaxWeight + 1e-3f);
                    if (has(v.Storage)) n++;
                }
                return n / (float)cars;
            }
            bool Any(Inventory inv, params string[] items) => items.Any(i => inv.Count(i) > 0);
            float abundance = s.World.Settings.LootAbundance;
            Assert.That(Of("police", "vehicle_police", i => Any(i, "pistol", "shotgun")), Is.InRange(0.15f, 0.42f), $"a gun in one cruiser of four or so (abundance {abundance})");
            Assert.That(Of("police", "vehicle_police", i => Any(i, "9mm_rounds", "shotgun_shells")), Is.InRange(0.5f, 0.9f), "rounds in most");
            Assert.That(Of("police", "vehicle_police", i => Any(i, "vest_bullet_police")), Is.InRange(0.2f, 0.5f));
            Assert.That(Of("police", "vehicle_police", i => Any(i, "walkie_talkie")), Is.InRange(0.4f, 0.8f));
            Assert.That(Of("ambulance", "vehicle_ambulance", i => i.Count("bandage") >= 2), Is.GreaterThan(0.75f), "an ambulance always helps");
            Assert.That(Of("ambulance", "vehicle_ambulance", i => Any(i, "medkit", "antibiotics")), Is.InRange(0.4f, 0.85f));
            Assert.That(Of("van", "vehicle_tools", i => Any(i, "hammer", "screwdriver", "wrench", "crowbar", "pipe_wrench", "toolbox")), Is.GreaterThan(0.6f));
            Assert.That(Of("van", "vehicle_goods", i => Any(i, "canned_food", "water_bottle", "pop", "crisps", "snack_bar")), Is.GreaterThan(0.7f));
            Assert.That(Of("wagon", "vehicle_camping", i => Any(i, "sleeping_bag", "camping_tent_kit")), Is.InRange(0.3f, 0.7f));
            Assert.That(Of("taxi", "vehicle_taxi", i => Count(i) == 0), Is.InRange(0.25f, 0.7f), "a taxi holds little");
            Assert.AreEqual(0f, Of("sedan", "vehicle_car", i => Any(i, "pistol", "shotgun", "medkit", "9mm_rounds")), "a family car holds no arsenal");
            Assert.AreEqual(1f, Of("sedan", "", i => Count(i) == 0), "no table, nothing in it");
        }
    }
}
