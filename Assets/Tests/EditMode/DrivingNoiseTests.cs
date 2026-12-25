using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Vehicles;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Horn, car alarms, engines and crashes: what a vehicle is heard by (docs/VEHICLE_SYSTEM.md).</summary>
    public sealed class DrivingNoiseTests
    {
        private static GameSession Quiet()
        {
            GameSession g = TestSupport.NewSession();
            g.Threats.SpawningEnabled = false;
            return g;
        }

        /// <summary>A locked sedan beside the survivor, of a key that has an alarm or has none.</summary>
        private static VehicleState Parked(GameSession g, bool alarm = true)
        {
            VehicleDefinition def = TestSupport.Content.Vehicle("sedan");
            VehicleState v = VehicleService.Create(g.World, TestSupport.Content, def, g.Player.Position + new Vec3(2f, 0f, 0f), 0f);
            for (int i = 0; v.SeedKey.Length == 0 || CarAlarmRules.Has(g.World.Seed, v, def) != alarm; i++) v.SeedKey = "test:car" + i;
            v.Locked = true;
            v.LockId = "test lock";
            v.Battery = 80f;
            g.World.AddVehicle(v);
            return v;
        }

        private static List<NoiseEvent> Listen(GameSession g)
        {
            var heard = new List<NoiseEvent>();
            g.Zombies.Noise.Emitted += heard.Add;
            return heard;
        }

        [Test]
        public void AboutAQuarterOfLockedCars_HaveAnAlarm_AlwaysTheSameOnes()
        {
            VehicleDefinition def = TestSupport.Content.Vehicle("sedan");
            int with = 0;
            for (int i = 0; i < 400; i++)
            {
                var v = new VehicleState { SeedKey = "car:" + i };
                bool has = CarAlarmRules.Has(77, v, def);
                Assert.AreEqual(has, CarAlarmRules.Has(77, v, def));
                if (has) with++;
            }
            Assert.That(with, Is.InRange(70, 130));
            Assert.IsFalse(CarAlarmRules.Has(77, new VehicleState(), def), "a car that was built or spawned has none");
            for (int i = 0; i < 40; i++) Assert.IsFalse(CarAlarmRules.Has(77, new VehicleState { SeedKey = "quad:" + i }, TestSupport.Content.Vehicle("atv")));
        }

        [Test]
        public void ABreakIn_SetsTheAlarmOff_AndItCallsForFortySeconds()
        {
            GameSession g = Quiet();
            VehicleState v = Parked(g);
            var said = new List<string>();
            List<NoiseEvent> heard = Listen(g);
            using (g.Events.Subscribe<Notification>(n => said.Add(n.Message)))
                Assert.IsTrue(g.Vehicles.SmashWindow(v.Id).Ok);
            Assert.IsTrue(CarAlarmRules.Ringing(v, g.Now));
            Assert.IsTrue(said.Any(s => s.Contains("alarm")), string.Join(" | ", said));
            TestSupport.Run(g, 20);
            int calls = heard.Count(e => e.Source == CarAlarmRules.AlarmNoise);
            Assert.That(calls, Is.InRange(15, 25), "once a second");
            Assert.IsTrue(heard.Where(e => e.Source == CarAlarmRules.AlarmNoise).All(e => e.Radius == CarAlarmRules.Loudness));
            TestSupport.Run(g, 25);
            Assert.IsFalse(CarAlarmRules.Ringing(v, g.Now));
            Assert.AreEqual(0, v.AlarmUntil, "and it is forgotten");
            int after = heard.Count;
            TestSupport.Run(g, 5);
            Assert.AreEqual(after, heard.Count);
        }

        [Test]
        public void ACarWithoutOne_OrWithAFlatBattery_StaysQuiet()
        {
            GameSession g = Quiet();
            Assert.IsTrue(g.Vehicles.SmashWindow(Parked(g, alarm: false).Id).Ok);
            VehicleState flat = Parked(g);
            flat.Battery = 10f;
            Assert.IsTrue(g.Vehicles.SmashWindow(flat.Id).Ok);
            Assert.IsTrue(g.World.Vehicles.Values.All(v => v.AlarmUntil == 0));
        }

        [Test]
        public void AKnock_SetsItOff_AndItsKeySilencesIt()
        {
            GameSession g = Quiet();
            VehicleState v = Parked(g);
            List<NoiseEvent> heard = Listen(g);
            g.Vehicles.ReportCrash(v.Id, 4.5f);
            Assert.IsFalse(CarAlarmRules.Ringing(v, g.Now), "a nudge does not");
            g.Vehicles.ReportCrash(v.Id, 9f);
            Assert.IsTrue(CarAlarmRules.Ringing(v, g.Now));
            Assert.AreEqual(33f, heard.Last(e => e.Source == CarAlarmRules.CrashNoise).Radius, 1e-3);
            v.Locked = false; // with its key
            Assert.IsFalse(CarAlarmRules.Ringing(v, g.Now));
            TestSupport.Run(g, 2);
            Assert.AreEqual(0, v.AlarmUntil);
        }

        [Test]
        public void AFailedHotwire_WakesTheAlarm_AndARunningEngineEndsIt()
        {
            GameSession g = Quiet();
            g.Player.Inventory.TryAdd("screwdriver", 1);
            g.Player.Inventory.TryAdd("copper_wire", 60);
            bool rang = false;
            VehicleState v = null;
            // It may well take at once: car after car, until one has failed first.
            for (int car = 0; car < 12 && !rang; car++)
            {
                v = Parked(g);
                g.Player.Position = v.Position;
                Assert.IsTrue(g.Vehicles.SmashWindow(v.Id).Ok);
                v.AlarmUntil = 0;
                Assert.IsTrue(g.Vehicles.Enter(v.Id).Ok);
                for (int i = 0; i < 12 && !v.Hotwired; i++)
                {
                    OpResult r = g.Vehicles.Hotwire();
                    if (!r.Ok) Assert.AreEqual(v.Battery > CarAlarmRules.SetBattery, CarAlarmRules.Ringing(v, g.Now), r.Message);
                    rang |= CarAlarmRules.Ringing(v, g.Now);
                }
                Assert.IsTrue(v.Hotwired);
                Assert.IsTrue(g.Vehicles.Exit().Ok);
            }
            Assert.IsTrue(rang, "a slip under the dashboard sets it off");
            Assert.IsFalse(CarAlarmRules.Ringing(v, g.Now), "a car that runs is quiet");
        }

        [Test]
        public void TheHorn_IsHeard_UnlessTheBatteryIsFlat()
        {
            GameSession g = Quiet();
            VehicleState v = Parked(g);
            Assert.IsFalse(g.Vehicles.SoundHorn().Ok, "nobody is at the wheel");
            v.Locked = false;
            Assert.IsTrue(g.Vehicles.Enter(v.Id).Ok);
            List<NoiseEvent> heard = Listen(g);
            Assert.IsTrue(g.Vehicles.SoundHorn().Ok);
            Assert.AreEqual(CarAlarmRules.HornLoudness, heard.Single(e => e.Source == CarAlarmRules.HornNoise).Radius);
            v.Battery = 0f;
            OpResult r = g.Vehicles.SoundHorn();
            Assert.IsFalse(r.Ok);
            StringAssert.Contains("battery", r.Message);
            Assert.AreEqual(1, heard.Count(e => e.Source == CarAlarmRules.HornNoise));
        }

        [Test]
        public void TheHorn_BringsAnInfectedThatWouldNotHaveHeardTheEngine()
        {
            GameSession g = Quiet();
            VehicleState v = Parked(g);
            v.Locked = false;
            Assert.IsTrue(g.Vehicles.Enter(v.Id).Ok);
            Vec3 there = g.World.Layout.Ground(v.Position.X + 40f, v.Position.Z);
            ZombieState z = g.Zombies.Spawn(there, "wanderer", DeterministicRandom.Derive(4, "z"));
            TestSupport.Run(g, 2);
            float before = Vec3.DistanceXZ(z.Position, v.Position);
            for (int i = 0; i < 20; i++)
            {
                g.Vehicles.SoundHorn();
                TestSupport.Run(g, .5);
            }
            Assert.Less(Vec3.DistanceXZ(z.Position, v.Position), before - 2f, z.Mode.ToString());
        }

        [Test]
        public void AnEngineIsLouder_TheHarderItTurns_ButCallsNoStreetsOut()
        {
            Assert.AreEqual(24f, CarAlarmRules.EngineLoudness(24f, VehicleService.PlainRevs), 0.01f);
            Assert.Less(CarAlarmRules.EngineLoudness(24f, 0f), 18f);
            Assert.Greater(CarAlarmRules.EngineLoudness(24f, 1f), 34f);
            Assert.Less(CarAlarmRules.EngineLoudness(30f, 1f), Domain.Threats.InfectedPopulation.LoudNoise);
            Assert.Greater(CarAlarmRules.CrashLoudness(20f), CarAlarmRules.CrashLoudness(6f));
            Assert.LessOrEqual(CarAlarmRules.CrashLoudness(80f), 70f);
        }

        [Test]
        public void ARingingAlarm_RingsOnAfterLoading_ExactlyAsLong()
        {
            GameSession g = Quiet();
            VehicleState v = Parked(g);
            Assert.IsTrue(g.Vehicles.SmashWindow(v.Id).Ok);
            TestSupport.Run(g, 10);
            string text = SaveSerializer.Serialize(g.World, "alarm", 0);
            var again = new GameSession(TestSupport.Content, SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>()));
            again.Threats.SpawningEnabled = false;
            VehicleState loaded = again.World.Vehicles[v.Id];
            Assert.AreEqual(v.AlarmUntil, loaded.AlarmUntil);
            for (int i = 0; i < 40; i++)
            {
                TestSupport.Run(g, 1);
                TestSupport.Run(again, 1);
                Assert.AreEqual(v.AlarmUntil, loaded.AlarmUntil, $"after {i + 1} s");
            }
            Assert.AreEqual(0, loaded.AlarmUntil);
            // A quiet car leaves nothing in the save, and a save from before alarms loads quiet.
            StringAssert.DoesNotContain("AlarmUntil", SaveSerializer.Serialize(g.World, "alarm", 0));
        }
    }
}
