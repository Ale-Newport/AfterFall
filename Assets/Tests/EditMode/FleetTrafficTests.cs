using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What drives past: kinds that fit the street, long ones that stop, queue and turn as long ones must, and real ones behind a siren.</summary>
    public sealed class FleetTrafficTests
    {
        private static GameSession City(int seed = 20261107) => OutbreakTests.Start(OutbreakMode.Off, seed);

        private static IEnumerable<StreetTraffic.Car> All(GameSession g) => g.Traffic.Cars.Concat(g.Traffic.LocalCars);

        private static string Kinds(GameSession g) => string.Join(" ", All(g).Select(c => c.Vehicle.DefId));

        private static bool Touching(StreetTraffic.Car a, StreetTraffic.Car b) =>
            Vec3.DistanceXZ(a.Vehicle.Position, b.Vehicle.Position) < 7f &&
            FleetRules.Touch(a.Vehicle.Position, a.Vehicle.Yaw, a.HalfWidth, a.HalfLength, b.Vehicle.Position, b.Vehicle.Yaw, b.HalfWidth, b.HalfLength);

        [Test]
        public void AClockJump_DoesNotPutAnotherCommuterInTheParkedCar()
        {
            GameSession g = City();
            StreetTraffic.Car taken = g.Traffic.Cars.Single(c => c.Vehicle.SeedKey == "commuter:1:5");
            StreetTraffic.Car behind = g.Traffic.Cars.Single(c => c.Vehicle.SeedKey == "commuter:1:4");
            VehicleState v = taken.Vehicle;
            VehicleState parked = VehicleService.Create(g.World, g.Content, g.Content.Vehicle(v.DefId), v.Position, v.Yaw);
            parked.SeedKey = v.SeedKey;
            g.World.AddVehicle(parked);
            g.Traffic.Retire(taken, parked);
            g.Player.Position = parked.Position;

            // Advance the clock by exactly one space in this circuit. The step itself lasts one frame.
            const double frame = 1.0 / 60.0;
            Vec3 from = behind.Vehicle.Position;
            g.World.Clock.Advance(taken.Phase - behind.Phase + frame);
            g.Traffic.Step(frame);
            Assert.IsFalse(Touching(behind, taken), "A clock jump put the following car under the parked one");
            Assert.Less(Vec3.DistanceXZ(from, behind.Vehicle.Position), 0.2f);
            GameSession loaded = OutbreakTests.Reload(g);
            StreetTraffic.Car again = loaded.Traffic.Cars.Single(c => c.Vehicle.SeedKey == behind.Vehicle.SeedKey);
            Assert.Less(Vec3.DistanceXZ(behind.Vehicle.Position, again.Vehicle.Position), 0.05f);
        }

        [Test]
        public void TheTraffic_FitsTheStreets()
        {
            GameSession g = City();
            foreach (IGrouping<FleetQuarter, StreetTraffic.Car> q in All(g).GroupBy(c => c.Quarter))
                TestContext.WriteLine($"{q.Key} {q.Count()}: " + string.Join(", ", q.GroupBy(c => c.Vehicle.DefId).OrderByDescending(k => k.Count()).Select(k => $"{k.Key} {k.Count()}")));
            float Share(IEnumerable<StreetTraffic.Car> cars, params string[] kinds) => cars.Count(c => kinds.Contains(c.Vehicle.DefId)) / (float)cars.Count();
            StreetTraffic.Car[] country = All(g).Where(c => c.Quarter == FleetQuarter.Country).ToArray(), town = All(g).Where(c => c.Quarter == FleetQuarter.Town).ToArray();
            Assert.Greater(Share(g.Traffic.Cars, "taxi"), 0.12f, "taxis downtown");
            Assert.Greater(Share(g.Traffic.Cars, "van"), 0.06f, "deliveries downtown");
            Assert.That(g.Traffic.Cars.Count(c => c.Vehicle.DefId == "police"), Is.InRange(1, 4), "a patrol or two downtown");
            Assert.Greater(Share(country, "pickup", "suv"), 0.4f);
            Assert.Greater(Share(town, "hatchback", "sedan", "wagon"), 0.55f);
            Assert.Less(Share(country, "taxi"), 0.02f);
            CollectionAssert.AreEquivalent(TestSupport.Content.Vehicles.Keys.Where(k => k != "atv"), All(g).Select(c => c.Vehicle.DefId).Distinct());

            // A van needs five metres of street to turn round in, an ambulance six.
            var roads = g.World.Layout.Roads.Where(r => !r.Rail).SelectMany(r => Enumerable.Range(1, r.Points.Count - 1).Select(i => (A: r.Points[i - 1], B: r.Points[i], r.Width))).ToArray();
            foreach (StreetTraffic.Car car in All(g).Where(c => c.HalfLength > 2.45f))
            {
                float need = car.Vehicle.DefId == "ambulance" ? 6f : 5f;
                for (double t = 0; t < car.Route.Period; t += 3)
                {
                    Vec3 p = car.Route.Sample(t, out _, out _);
                    float widest = 0f;
                    foreach ((Vec3 a, Vec3 b, float width) in roads)
                        if (width > widest && Math.Min(a.X, b.X) < p.X + 6f && Math.Max(a.X, b.X) > p.X - 6f && Math.Min(a.Z, b.Z) < p.Z + 6f && Math.Max(a.Z, b.Z) > p.Z - 6f &&
                            WorldLayout.DistanceToSegmentXZ(p.X, p.Z, a, b, out _) < width * 0.5f) widest = width;
                    if (widest > 0f) Assert.GreaterOrEqual(widest, need, $"{car.Vehicle.SeedKey} {car.Vehicle.DefId} at {p}");
                }
            }
        }

        [Test]
        public void TheSameWorld_HasTheSameTraffic_AndAnOldSaveItsOwn()
        {
            GameSession g = City();
            Assert.AreEqual(Kinds(g), Kinds(City()));
            Assert.AreNotEqual(Kinds(g), Kinds(City(7)));

            // One was handed over in a game from before: it keeps what it was. The others drive on where they were.
            StreetTraffic.Car car = g.Traffic.Cars.First(c => c.Vehicle.DefId == "taxi");
            VehicleState old = VehicleService.Create(g.World, g.Content, g.Content.Vehicle("sedan"), car.Vehicle.Position, car.Vehicle.Yaw);
            old.SeedKey = car.Vehicle.SeedKey;
            old.LockId = "Sedan · KC-1234";
            g.World.AddVehicle(old);
            g.Player.Position = g.World.Layout.Ground(1360f, 6970f) + new Vec3(0f, 100f, 0f);
            for (int i = 0; i < 240; i++)
            {
                g.World.Clock.Advance(0.25);
                g.Traffic.Step(0.25);
            }
            GameSession r = OutbreakTests.Reload(g);
            VehicleState kept = r.World.Vehicles.Values.Single(v => v.SeedKey == old.SeedKey);
            Assert.AreEqual("sedan", kept.DefId);
            Assert.AreEqual(old.LockId, kept.LockId);
            Assert.IsFalse(All(r).Any(c => c.Vehicle.SeedKey == old.SeedKey));
            Dictionary<string, StreetTraffic.Car> now = All(r).ToDictionary(c => c.Vehicle.SeedKey);
            foreach (StreetTraffic.Car c in All(g).Where(c => c != car))
            {
                Assert.AreEqual(c.Vehicle.DefId, now[c.Vehicle.SeedKey].Vehicle.DefId, c.Vehicle.SeedKey);
                Assert.Less(Vec3.DistanceXZ(c.Vehicle.Position, now[c.Vehicle.SeedKey].Vehicle.Position), 0.05f, c.Vehicle.SeedKey);
            }
            Assert.AreEqual(SaveOf(g), SaveOf(g));
        }

        private static string SaveOf(GameSession g) =>
            Afterfall.Persistence.SaveSerializer.ParseObject(Afterfall.Persistence.SaveSerializer.Serialize(g.World, "fleet", 1))["payload"]["World"].ToString();

        [Test]
        public void ALongOne_WaitsWithItsNoseAtTheLine()
        {
            GameSession g = City();
            Vec3 middle = NorthbridgeJunction.Centre;
            g.Player.Position = g.World.Layout.Ground(middle.X, middle.Z) + new Vec3(0f, 100f, 0f);
            var noses = new Dictionary<string, float>();
            for (int i = 0; i < 4 * 900; i++)
            {
                g.World.Clock.Advance(0.25);
                g.Traffic.Step(0.25);
                foreach (StreetTraffic.Car c in g.Traffic.Cars)
                    if (c.Route.Arm >= 0 && c.Speed < 0.01f && c.ToStop < 1f) noses[c.Vehicle.DefId] = c.ToStop - c.HalfLength;
            }
            TestContext.WriteLine(string.Join(", ", noses.Select(n => $"{n.Key} {n.Value:0.00}")));
            Assert.IsTrue(noses.ContainsKey("van"));
            Assert.GreaterOrEqual(noses.Count, 5);
            foreach (KeyValuePair<string, float> n in noses) Assert.That(n.Value, Is.InRange(-2.27f, -1.5f), n.Key + " by the middle of its bonnet");
            foreach (string kind in noses.Keys.Where(k => FleetRules.HalfLength(k) >= 2.25f)) Assert.AreEqual(-2.2f, noses[kind], 0.08f, kind);
        }

        [Test]
        public void HoursOfVansAndAmbulances_NeitherLockUp_NorTouch()
        {
            // Far more of them than there ever are: every second one a van, the others ambulances, in every street.
            foreach (bool allLong in new[] { false, true })
                foreach (Vec3 place in new[] { new Vec3(1465f, 0f, 7069f), new Vec3(7043f, 0f, 2194f), new Vec3(8400f, 0f, 4600f) })
                {
                    GameSession g = City();
                    if (allLong)
                        foreach (StreetTraffic.Car car in All(g)) Become(car, car.Slot % 2 == 0 ? "van" : "ambulance");
                    g.Player.Position = g.World.Layout.Ground(place.X, place.Z) + new Vec3(0f, 100f, 0f);
                    g.Streaming.Warm(g.Player.Position);
                    var moved = new Dictionary<StreetTraffic.Car, (float At, double Since)>();
                    var near = new List<StreetTraffic.Car>();
                    double travelled = 0;
                    for (int tick = 0; tick < 4 * 5400; tick++)
                    {
                        g.World.Clock.Advance(0.25);
                        g.Traffic.Step(0.25);
                        // As in the game: whoever jumped off the road before a bus walks on after a while, and the drivers wait for that.
                        g.Traffic.Panic(0.25);
                        if (tick % 8 != 0) continue;
                        near.Clear();
                        near.AddRange(g.Traffic.Cars.Concat(g.Traffic.NearbyCars).Where(c => Vec3.DistanceXZ(c.Vehicle.Position, place) < 230f));
                        for (int a = 0; a < near.Count; a++)
                        {
                            StreetTraffic.Car car = near[a];
                            travelled += car.Speed * 2f;
                            if (!moved.TryGetValue(car, out var last) || Math.Abs(car.Metres - last.At) > 2f) moved[car] = (car.Metres, g.Now);
                            else Assert.Less(g.Now - last.Since, 200, $"{car.Vehicle.SeedKey} {car.Vehicle.DefId} stands at {car.Vehicle.Position}, all long: {allLong}");
                            for (int b = 0; b < a; b++) Assert.IsFalse(Touching(car, near[b]), $"{car.Vehicle.SeedKey} {car.Vehicle.DefId} and {near[b].Vehicle.SeedKey} {near[b].Vehicle.DefId} at {car.Vehicle.Position}");
                            foreach (VehicleState v in g.World.Vehicles.Values)
                                if (Vec3.DistanceXZ(car.Vehicle.Position, v.Position) < 6f)
                                    Assert.IsFalse(FleetRules.Touch(car.Vehicle.Position, car.Vehicle.Yaw, car.HalfWidth, car.HalfLength, v.Position, v.Yaw, FleetRules.HalfWidth(v.DefId), FleetRules.HalfLength(v.DefId)), $"{car.Vehicle.SeedKey} into {v.SeedKey}");
                        }
                    }
                    TestContext.WriteLine($"{place}, all long {allLong}: {travelled / 1000f:0} km driven in 90 minutes");
                    Assert.Greater(travelled, 60000);
                }
        }

        [Test]
        public void TwoLongOnes_AreNeverTogetherInAStretchTooNarrowForBoth()
        {
            // The shared stretches are private to the traffic; measured here from bumper to bumper, not from the middle.
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            GameSession g = City();
            foreach (StreetTraffic.Car car in All(g)) Become(car, "ambulance");
            var passages = (Array)typeof(StreetTraffic).GetField("_passages", hidden).GetValue(g.Traffic);
            var services = (StreetTraffic.Car[])typeof(StreetTraffic).GetField("_services", hidden).GetValue(g.Traffic);
            var shared = new List<(StreetTraffic.Car A, StreetTraffic.Car B, float StartA, float SpanA, float StartB, float SpanB)>();
            for (int i = 0; i < passages.Length; i++)
                foreach (object gate in (Array)passages.GetValue(i))
                {
                    int j = Get<int>(gate, "Other");
                    if (j <= i || services[i] == null || services[j] == null) continue;
                    foreach (object rival in (Array)passages.GetValue(j))
                        if (Get<int>(rival, "Other") == i) shared.Add((services[i], services[j], Get<float>(gate, "Start"), Get<float>(gate, "Span"), Get<float>(rival, "Start"), Get<float>(rival, "Span")));
                }
            float over = FleetRules.Overhang("ambulance");
            bool In(StreetTraffic.Car car, float start, float span) => (car.Metres - start + over + car.Route.Length) % car.Route.Length < span + 2 * over - 0.1f;
            Vec3 place = shared.GroupBy(s => ((int)(s.A.Vehicle.Position.X / 200f), (int)(s.A.Vehicle.Position.Z / 200f))).OrderByDescending(c => c.Count()).First().First().A.Vehicle.Position;
            g.Player.Position = g.World.Layout.Ground(place.X, place.Z) + new Vec3(0f, 100f, 0f);
            int passed = 0, waited = 0, together = 0;
            var alone = new HashSet<int>();
            for (int tick = 0; tick < 4 * 1800; tick++)
            {
                g.World.Clock.Advance(0.25);
                g.Traffic.Step(0.25);
                for (int i = 0; i < shared.Count; i++)
                {
                    (StreetTraffic.Car a, StreetTraffic.Car b, float startA, float spanA, float startB, float spanB) = shared[i];
                    if (Vec3.DistanceXZ(a.Vehicle.Position, place) > 280f && Vec3.DistanceXZ(b.Vehicle.Position, place) > 280f) continue;
                    bool inA = In(a, startA, spanA), inB = In(b, startB, spanB);
                    if (inA && inB && alone.Contains(i)) together++;
                    // Two that began inside have to drive apart first.
                    if (!inA || !inB) alone.Add(i);
                    if (inA && !inB)
                    {
                        passed++;
                        float left = (startB - b.Metres + b.Route.Length) % b.Route.Length - over;
                        if (left < 1f && b.Speed < 0.05f) waited++;
                    }
                }
            }
            TestContext.WriteLine($"{shared.Count} narrow stretches; around {place}: {passed} looks with one in one, {waited} with the other waiting before it, {together} with both in it");
            Assert.Greater(passed, 100);
            Assert.Greater(waited, 20);
            Assert.AreEqual(0, together);
        }

        private static T Get<T>(object of, string field) => (T)of.GetType().GetField(field).GetValue(of);

        [Test]
        public void WhatIsParked_StandsInNoLane()
        {
            GameSession g = City();
            WorldLayout l = g.World.Layout;
            var cells = new Dictionary<(int, int), List<VehicleSeed>>();
            for (int x = 0; x < l.ChunksAcross; x++)
                for (int z = 0; z < l.ChunksAcross; z++)
                {
                    var c = new ChunkContent(x, z);
                    l.Chunks.Populate(l, c);
                    foreach (VehicleSeed v in c.Vehicles)
                        for (int a = -1; a <= 1; a++)
                            for (int b = -1; b <= 1; b++)
                            {
                                (int, int) cell = ((int)(v.Position.X / 16f) + a, (int)(v.Position.Z / 16f) + b);
                                if (!cells.TryGetValue(cell, out List<VehicleSeed> list)) cells[cell] = list = new List<VehicleSeed>();
                                list.Add(v);
                            }
                }
            // The place of an ordinary one is the old draw's. Where that is too near a lane already, whatever stands there is.
            var worse = new HashSet<string>();
            var before = new HashSet<string>();
            foreach (StreetTraffic.Car car in All(g))
                for (double t = 0; t < car.Route.Period; t += 0.1)
                {
                    Vec3 p = car.Route.Sample(t, out Vec3 way, out _);
                    if (!cells.TryGetValue(((int)(p.X / 16f), (int)(p.Z / 16f)), out List<VehicleSeed> near)) continue;
                    float yaw = (float)(Math.Atan2(way.X, way.Z) * 180 / Math.PI);
                    foreach (VehicleSeed v in near)
                    {
                        if (v.Key.StartsWith(BasinWorld.ServicePrefix)) Assert.Greater(Vec3.DistanceXZ(p, v.Position), 2.36f, $"{v.Key} {v.DefId} stands in the way at {p}");
                        if (FleetRules.Touch(p, yaw, FleetRules.HalfWidth("sedan"), FleetRules.HalfLength("sedan"), v.Position, v.Yaw, FleetRules.HalfWidth(v.Drawn == "" ? v.DefId : v.Drawn), FleetRules.HalfLength(v.Drawn == "" ? v.DefId : v.Drawn))) before.Add(v.Key);
                        if (FleetRules.Touch(p, yaw, car.HalfWidth, car.HalfLength, v.Position, v.Yaw, FleetRules.HalfWidth(v.DefId), FleetRules.HalfLength(v.DefId))) worse.Add(v.Key);
                    }
                }
            TestContext.WriteLine("too near a lane since the old draw: " + string.Join(", ", before));
            worse.ExceptWith(before);
            Assert.IsEmpty(worse);
            Assert.LessOrEqual(before.Count, 2);
        }

        /// <summary>The wheel of a car that goes along its route, worked out from the bend it drives: straight on it stands still, in a turn it goes the right way round.</summary>
        [Test]
        public void TheDrivers_SteerIntoTheirBends()
        {
            // On a circle the angle is that of the wheelbase to the radius; backing up it is the same one.
            Assert.AreEqual(0f, HandlingRules.SteerFor(0f, 1f, 2.6f, 34f), 1e-5f);
            float ten = (float)(Math.Atan(2.6 / 10.0) * 180 / Math.PI) / 34f, turned = (float)(0.5 / 10.0 * 180 / Math.PI);
            Assert.AreEqual(ten, HandlingRules.SteerFor(turned, 0.5f, 2.6f, 34f), 1e-3f, "to the right");
            Assert.AreEqual(-ten, HandlingRules.SteerFor(-turned, 0.5f, 2.6f, 34f), 1e-3f, "to the left");
            Assert.AreEqual(ten, HandlingRules.SteerFor(-turned, -0.5f, 2.6f, 34f), 1e-3f, "backwards");
            Assert.AreEqual(1f, HandlingRules.SteerFor(80f, 0.5f, 2.6f, 34f));
            Assert.AreEqual(0f, HandlingRules.SteerFor(80f, 0f, 2.6f, 34f));

            GameSession g = City();
            foreach (StreetTraffic.Car car in g.Traffic.Cars.Take(4))
            {
                VehicleDefinition def = TestSupport.Content.Vehicles[car.Vehicle.DefId];
                float wheel = 0f, wanted = 0f, last = 0f, still = 0f, bends = 0f, wrong = 0f, most = 0f, jerk = 0f;
                Vec3 from = car.Route.Sample(0, out Vec3 was, out _);
                float yaw = Yaw(was);
                const float dt = 1f / 60f;
                for (double t = dt; t < car.Route.Period; t += dt)
                {
                    Vec3 p = car.Route.Sample(t, out Vec3 way, out _);
                    float moved = (p.X - from.X) * way.X + (p.Z - from.Z) * way.Z, round = MathF.IEEERemainder(Yaw(way) - yaw, 360f);
                    if (MathF.Abs(moved) > 0.4f)
                    {
                        wanted = HandlingRules.SteerFor(round, moved, def.WheelFrontZ - def.WheelRearZ, def.MaxSteerDegrees);
                        from = p;
                        yaw = Yaw(way);
                    }
                    wheel = HandlingRules.Steer(wheel, wanted, dt);
                    jerk = MathF.Max(jerk, MathF.Abs(wheel - last));
                    last = wheel;
                    most = MathF.Max(most, MathF.Abs(wheel));
                    if (MathF.Abs(wanted) < 0.02f) still += dt;
                    if (MathF.Abs(wanted) < 0.15f) continue;
                    bends += dt;
                    if (wheel * wanted < 0f) wrong += dt;
                }
                TestContext.WriteLine($"{car.Vehicle.SeedKey} {car.Vehicle.DefId}: {bends:0.0} of {car.Route.Period:0} s in bends, {wrong:0.00} s with the wheel the wrong way, at most {most:0.00}, {still:0.0} s straight on");
                Assert.Greater(still, car.Route.Period * 0.8f, "straight on the wheel does not tremble");
                Assert.Greater(most, 0.3f, "they go round corners");
                Assert.Less(wrong, bends * 0.1f, "with the bend, not against it");
                Assert.Less(jerk, HandlingRules.ReturnRate * dt + 1e-4f);
            }
        }

        private static float Yaw(Vec3 way) => (float)(Math.Atan2(way.X, way.Z) * 180 / Math.PI);

        [Test]
        public void TheSirens_AreAPoliceCarAndAnAmbulance_AndTheSameAfterLoading()
        {
            var seen = new HashSet<string>();
            for (int salt = 0; salt < 6; salt++)
            {
                string pair = CityEventRules.SirenKind(salt, 0) + "+" + CityEventRules.SirenKind(salt, 1);
                seen.Add(pair);
                StringAssert.Contains("police", pair);
            }
            CollectionAssert.AreEquivalent(new[] { "police+ambulance", "ambulance+police", "police+police" }, seen);

            GameSession g = OutbreakTests.StandAt(OutbreakTests.Start(OutbreakMode.FirstDays), new Vec3(1465f, 0f, 7069f));
            g.World.Settings.CityEvents = CityEventRate.Off;
            g.World.Settings.SurvivalDrain = 0;
            Assert.IsTrue(g.Creative.EnableDeveloperTools().Ok);
            TestSupport.Run(g, 5);
            OpResult made = g.Creative.MakeCityEvent(CityEventKind.Sirens);
            Assert.IsTrue(made.Ok, made.Message);
            CityEvent e = g.World.CityEvents.Active;
            for (int i = 0; i < 2; i++) Assert.AreEqual(CityEventRules.SirenKind(e.Salt, i), g.Traffic.Sirens[i].Vehicle.DefId);
            GameSession r = null;
            double began = g.Now;
            int looks = 0;
            while (g.World.CityEvents.Active != null && g.Now < began + 240)
            {
                TestSupport.Run(g, 0.5f);
                if (r == null && g.Now > began + 10)
                {
                    r = OutbreakTests.Reload(g);
                    TestSupport.Run(r, 0.5f);
                    CollectionAssert.AreEqual(g.Traffic.Sirens.Select(c => c.Vehicle.DefId), r.Traffic.Sirens.Select(c => c.Vehicle.DefId));
                }
                foreach (StreetTraffic.Car siren in g.Traffic.Sirens)
                    foreach (StreetTraffic.Car car in g.Traffic.Cars.Concat(g.Traffic.NearbyCars).Concat(g.Traffic.Sirens))
                        if (car != siren)
                        {
                            looks++;
                            Assert.IsFalse(Touching(siren, car), $"{siren.Vehicle.DefId} into {car.Vehicle.SeedKey} {car.Vehicle.DefId} at {car.Vehicle.Position}");
                        }
            }
            Assert.Greater(looks, 0);
            Assert.Less(g.Now - began, 200, "and they get through");
        }

        [Test]
        public void ATakenOverCar_IsWhatItWas_WithItsLoadAndItsLightBar()
        {
            GameSession g = City();
            StreetTraffic.Car car = g.Traffic.Cars.First(c => c.Vehicle.DefId == "police");
            g.Player.Position = car.Vehicle.Position + car.Forward * 9f;
            for (int i = 0; i < 400 && !g.Vehicles.Hail(car).Ok; i++)
            {
                g.World.Clock.Advance(0.25);
                g.Traffic.Step(0.25);
                g.Player.Position = car.Vehicle.Position + car.Forward * 9f;
            }
            for (int i = 0; i < 16; i++)
            {
                g.World.Clock.Advance(0.125);
                g.Traffic.Step(0.125);
            }
            g.Player.Position = car.Vehicle.Position + new Vec3(car.Forward.Z, 0f, -car.Forward.X) * 1.7f;
            OpResult took = g.Vehicles.TakeWheel(car);
            Assert.IsTrue(took.Ok, took.Message);
            VehicleState v = g.Vehicles.Current;
            Assert.AreEqual("police", v.DefId);
            Assert.AreEqual(car.Vehicle.SeedKey, v.SeedKey);
            Assert.AreEqual("lightbar", v.Fitted[VehicleFitRules.Lightbar]);
            Assert.AreEqual("vehicle_police", car.LoadTable);
            Assert.Greater(Enumerable.Range(0, v.Storage.SlotCount).Sum(i => v.Storage.GetSlot(i).Quantity), 0, "something of the trade is in it");
        }

        /// <summary>Walks about a fallen district and returns the cars of its traffic that were left standing there.</summary>
        private static VehicleState[] LeftIn(GameSession g)
        {
            Vec3 middle = g.Player.Position;
            for (int i = 0; i < 24; i++)
            {
                g.Player.Position = g.World.Layout.Ground(middle.X + (i % 6 - 3) * 60, middle.Z + (i / 6 - 2) * 60);
                TestSupport.Run(g, 8, .25);
            }
            return g.World.Vehicles.Values.Where(v => v.SeedKey.StartsWith("commuter:")).ToArray();
        }

        private static int[] OffTheRoad(GameSession g) => Enumerable.Range(0, g.World.Outbreak.Off.Length).Where(i => g.World.Outbreak.Off[i]).ToArray();

        private static void ToHour(GameSession g, double hour)
        {
            g.World.Clock.Advance((hour - g.World.Clock.Hours24 + 24) % 24 * g.World.Clock.SecondsPerGameHour);
            TestSupport.Run(g, 30, .25);
        }

        [Test]
        public void ByNight_TheVansAreAtHome_AndThePatrolsOut_WithoutAnOutbreakToo()
        {
            GameSession g = City();
            g.Threats.SpawningEnabled = false;
            g.World.Zombies.Clear();
            ToHour(g, 12);
            Dictionary<string, int> noon = Count(All(g));
            Assert.IsEmpty(OffTheRoad(g));
            Assert.IsFalse(Persistence.SaveSerializer.Serialize(g.World, "day", 1).Contains("\"Settled\":"), "By day there is nothing to save");
            ToHour(g, 3);
            Dictionary<string, int> night = Count(All(g));
            TestContext.WriteLine("12:00 " + Print(noon));
            TestContext.WriteLine("03:00 " + Print(night));
            int all = noon.Values.Sum(), left = night.Values.Sum();
            Assert.That(left, Is.InRange(all / 5, all / 2));
            Assert.LessOrEqual(Of(night, "van"), Of(noon, "van") / 20);
            Assert.GreaterOrEqual(Of(night, "police"), Of(noon, "police") * .75f);
            Assert.GreaterOrEqual(Of(night, "ambulance"), Of(noon, "ambulance") * .75f);
            Assert.That(Of(night, "taxi"), Is.InRange(Of(noon, "taxi") * .35f, Of(noon, "taxi") * .7f));
            Assert.Less(Of(night, "hatchback"), Of(noon, "hatchback") * .5f);

            // Loaded, the same are off the road, and the night goes on as it would have.
            GameSession loaded = OutbreakTests.Reload(g);
            for (int i = 0; i < 3; i++)
            {
                CollectionAssert.AreEqual(OffTheRoad(g), OffTheRoad(loaded));
                CollectionAssert.AreEqual(All(g).Select(c => c.Vehicle.SeedKey), All(loaded).Select(c => c.Vehicle.SeedKey));
                TestSupport.Run(g, 5, .25);
                TestSupport.Run(loaded, 5, .25);
            }

            // By day they are back, but for the few whose narrow street somebody else has just now.
            ToHour(g, 10);
            Assert.LessOrEqual(OffTheRoad(g).Length, all / 100);
            Assert.GreaterOrEqual(Of(Count(All(g)), "van"), Of(noon, "van") - 1);

            // An outbreak may begin in such a night: whoever is at home comes out of it again.
            ToHour(g, 2);
            Assert.IsTrue(g.StartOutbreak(OutbreakMode.FirstDays).Ok);
            TestSupport.Run(g, 5, .25);
            Assert.That(All(g).Count(), Is.InRange(all / 5, all / 2));
            Assert.AreEqual(all, All(g).Count() + OffTheRoad(g).Length);
        }

        private static Dictionary<string, int> Count(IEnumerable<StreetTraffic.Car> cars) => cars.GroupBy(c => c.Vehicle.DefId).ToDictionary(k => k.Key, k => k.Count());

        private static int Of(Dictionary<string, int> kinds, string kind) => kinds.TryGetValue(kind, out int n) ? n : 0;

        private static string Print(Dictionary<string, int> kinds) => string.Join(", ", kinds.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + " " + k.Value));

        [Test]
        public void ACarLeftInTheFall_HoldsFoodOfThatDay_AndOneThatDrivesFoodOfToday()
        {
            GameSession g = OutbreakTests.StandAt(OutbreakTests.Start(OutbreakMode.WeeksLater), new Vec3(1465f, 0f, 7069f));
            g.PlaceInView = _ => false;
            // All of them farmers with a good load: something that spoils lies in every third or fourth.
            g.World.Settings.LootAbundance = 4f;
            foreach (StreetTraffic.Car car in All(g)) Farmer(car);
            int found = 0;
            foreach (VehicleState v in LeftIn(g))
                foreach (ItemStack food in Perishable(g, v))
                {
                    found++;
                    Assert.AreEqual(g.LootDate(v.Position), food.State.Created, 0.01, v.SeedKey);
                    Assert.Greater(g.World.Clock.GameHours - food.State.Created, 24 * 10);
                }
            Assert.Greater(found, 0);

            GameSession living = City();
            living.World.Settings.LootAbundance = 4f;
            living.World.Clock.Advance(40 * living.World.Clock.SecondsPerGameHour);
            found = 0;
            TestSupport.Run(living, 0.1f);
            foreach (StreetTraffic.Car car in living.Traffic.Cars.ToArray())
            {
                Farmer(car);
                VehicleState left = LeaveAt(living, car);
                foreach (ItemStack food in Perishable(living, left))
                {
                    found++;
                    Assert.AreEqual(living.World.Clock.GameHours, food.State.Created, 0.01);
                }
            }
            Assert.Greater(found, 2);
        }

        private static void Become(StreetTraffic.Car car, string kind) =>
            typeof(StreetTraffic.Car).GetMethod("Become", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(car, new object[] { kind });

        private static void Farmer(StreetTraffic.Car car)
        {
            Become(car, "pickup");
            typeof(StreetTraffic.Car).GetProperty("Quarter").SetValue(car, FleetQuarter.Country);
        }

        /// <summary>Its driver gets out and runs, as StreetTraffic has them do.</summary>
        private static VehicleState LeaveAt(GameSession g, StreetTraffic.Car car)
        {
            object host = typeof(StreetTraffic).GetField("_host", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(g.Traffic);
            Assert.IsTrue(((IStreetHost)host).LeaveCar(car, true));
            return g.World.Vehicles.Values.Single(v => v.SeedKey == car.Vehicle.SeedKey);
        }

        private static IEnumerable<ItemStack> Perishable(GameSession g, VehicleState v) =>
            Enumerable.Range(0, v.Storage.SlotCount).Select(i => v.Storage.GetSlot(i)).Where(s => !s.IsEmpty && g.Content.Items.Get(s.ItemId).Food?.Perishable == true);

        [Test]
        public void CarsLeftInTheFall_AreNamedAfterWhatTheyAre()
        {
            GameSession g = OutbreakTests.StandAt(OutbreakTests.Start(OutbreakMode.WeeksLater), new Vec3(1465f, 0f, 7069f));
            g.PlaceInView = _ => false;
            VehicleState[] left = LeftIn(g);
            Assert.Greater(left.Length, 3);
            Assert.Greater(left.Select(v => v.DefId).Distinct().Count(), 2);
            foreach (VehicleState v in left)
            {
                StringAssert.StartsWith(FleetRules.Word(v.DefId), v.LockId.ToLowerInvariant());
                foreach (VehicleState o in g.World.Vehicles.Values)
                    if (o != v) Assert.IsFalse(FleetRules.Touch(v.Position, v.Yaw, FleetRules.HalfWidth(v.DefId), FleetRules.HalfLength(v.DefId), o.Position, o.Yaw, FleetRules.HalfWidth(o.DefId), FleetRules.HalfLength(o.DefId)), v.SeedKey);
            }
        }
    }
}
