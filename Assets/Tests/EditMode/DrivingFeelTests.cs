using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Vehicles;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The rules behind how a vehicle drives: gears, ground, steering, brakes (docs/VEHICLE_SYSTEM.md).</summary>
    public sealed class DrivingFeelTests
    {
        private static VehicleDefinition Def(string id) => TestSupport.Content.Vehicle(id);

        /// <summary>A straight run on the rules alone, wheels that spin only as far as the ground lets them: speed after a time.</summary>
        private static float Run(VehicleDefinition def, RoadSurface surface, float wet, float throttle, float seconds, Action<Gearbox, float, float> each = null)
        {
            var box = new Gearbox(def);
            const float dt = 0.02f;
            float v = 0f, most = SurfaceRules.Grip(surface, wet) * SurfaceRules.Traction(surface, def.FourWheelDrive) * HandlingRules.ForwardGrip * def.TyreGrip * def.Mass * 9.81f * (def.FourWheelDrive ? 1f : 0.5f);
            for (float t = 0f; t < seconds; t += dt)
            {
                float torque = box.Step(DrivetrainRules.WheelRpm(def, v), throttle, true, throttle < 0f, dt, out float holding);
                float force = Math.Max(-most, Math.Min(most, torque / def.WheelRadius)) - Math.Sign(v) * (holding / def.WheelRadius + DrivetrainRules.RollingForce(def, surface, v) + DrivetrainRules.AirDrag(def) * v * v);
                v += force / def.Mass * dt;
                each?.Invoke(box, t, v);
            }
            return v;
        }

        private static string[] Kinds => TestSupport.Content.Vehicles.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray();

        [TestCaseSource(nameof(Kinds))]
        public void EachVehicle_ReachesItsTopSpeed_ThroughEveryGear(string id)
        {
            VehicleDefinition def = Def(id);
            int highest = 1, last = 1, shifts = 0;
            float v = Run(def, RoadSurface.Asphalt, 0f, 1f, 90f, (box, t, speed) =>
            {
                if (box.Gear != last) shifts++;
                Assert.LessOrEqual(Math.Abs(box.Gear - last), 1, "gears are not skipped");
                last = box.Gear;
                highest = Math.Max(highest, box.Gear);
                Assert.LessOrEqual(box.Rpm, DrivetrainRules.Redline(def) + 1f);
            });
            Assert.AreEqual(def.MaxSpeedKmh, v * 3.6f, def.MaxSpeedKmh * 0.05f, "top speed");
            Assert.AreEqual(DrivetrainRules.Gears, highest);
            Assert.AreEqual(DrivetrainRules.Gears - 1, shifts, "it does not hunt between gears");
        }

        [Test]
        public void ASedan_TakesAsLongAsASedanDoes()
        {
            float hundred = 0f, fifty = 0f;
            Run(Def("sedan"), RoadSurface.Asphalt, 0f, 1f, 40f, (box, t, v) =>
            {
                if (fifty == 0f && v * 3.6f >= 50f) fifty = t;
                if (hundred == 0f && v * 3.6f >= 100f) hundred = t;
            });
            Assert.That(fifty, Is.InRange(3f, 6f), "0 to 50 km/h");
            Assert.That(hundred, Is.InRange(10f, 18f), "0 to 100 km/h");
        }

        /// <summary>What a driver compares: seconds to 60 km/h, metres to stand from 60, the speed a field allows, litres on 100 km.</summary>
        private sealed class Figures
        {
            public float ToSixty, Stands, Field, WetField, Litres;
        }

        private static Figures Measure(string id)
        {
            VehicleDefinition def = Def(id);
            var f = new Figures { Stands = HandlingRules.StoppingMetres(60f / 3.6f, def.TyreGrip), Litres = def.FuelPerKm * 100f };
            Run(def, RoadSurface.Asphalt, 0f, 1f, 40f, (box, t, v) => { if (f.ToSixty == 0f && v * 3.6f >= 60f) f.ToSixty = t; });
            f.Field = Run(def, RoadSurface.Grass, 0f, 1f, 60f) * 3.6f;
            f.WetField = Run(def, RoadSurface.Grass, 1f, 1f, 10f) * 3.6f;
            return f;
        }

        [Test]
        public void EachVehicle_DrivesDifferently_AndEachIsBestAtSomething()
        {
            Dictionary<string, Figures> all = Kinds.ToDictionary(id => id, Measure);
            foreach (KeyValuePair<string, Figures> kv in all.OrderBy(k => k.Value.ToSixty))
            {
                VehicleDefinition d = Def(kv.Key);
                Figures f = kv.Value;
                TestContext.WriteLine($"{d.Name,-15} 0-60 {f.ToSixty,4:0.0} s, stands from 60 in {f.Stands,4:0.0} m, top {d.MaxSpeedKmh:0}, field {f.Field:0} (10 s wet {f.WetField:0}) km/h, {f.Litres:0.0} L/100, {d.StorageMaxWeight:0} kg, tows {d.TowMass:0}, heard {d.EngineNoise:0} m");
            }
            string[] roofed = Kinds.Where(id => Def(id).Doors > 0).ToArray();
            string Best(Func<string, float> by) => roofed.OrderByDescending(by).First();
            Assert.AreEqual("police", Best(id => -all[id].ToSixty));
            Assert.AreEqual("police", Best(id => Def(id).MaxSpeedKmh));
            Assert.AreEqual("hatchback", Best(id => -all[id].Litres));
            Assert.AreEqual("hatchback", Best(id => -Def(id).EngineNoise));
            Assert.AreEqual("taxi", Best(id => Def(id).FuelCapacity / Def(id).FuelPerKm), "a taxi goes furthest on one tank");
            Assert.AreEqual("suv", Best(id => all[id].Field));
            Assert.AreEqual("suv", Best(id => all[id].WetField));
            Assert.AreEqual("suv", Best(id => Def(id).TowMass));
            Assert.AreEqual("van", Best(id => Def(id).StorageMaxWeight));
            Assert.AreEqual("wagon", roofed.Where(id => all[id].ToSixty < 6.2f && all[id].Stands < 11.5f).OrderByDescending(id => Def(id).StorageMaxWeight).First(), "of those that drive like a car the estate carries most");
            Assert.AreEqual("sedan", roofed.Where(id => id != "police").OrderBy(id => all[id].ToSixty).First(), "of what everybody drives the sedan is the quickest");
            Assert.AreEqual("pickup", roofed.Where(id => Def(id).Cargo == VehicleCargo.Bed).Single());
            Assert.Less(all["van"].Field, all["sedan"].Field, "a van belongs on the road");
            // The heavy ones drive like it: slow to pull away, long to stop.
            foreach (string id in new[] { "van", "ambulance" })
            {
                Assert.Greater(all[id].ToSixty, all["sedan"].ToSixty * 1.2f, id);
                Assert.Greater(all[id].Stands, all["sedan"].Stands * 1.25f, id);
                Assert.Greater(Def(id).Lean, 1.4f, id);
            }
            foreach (Figures f in all.Values)
            {
                Assert.That(f.ToSixty, Is.InRange(3.5f, 10f));
                Assert.That(f.Stands, Is.InRange(9f, 16f));
                Assert.Greater(f.WetField, 25f, "none is stuck on a wet meadow");
            }
        }

        [Test]
        public void NoCar_FallsOver_BeforeItsTyresLetGo()
        {
            foreach (string id in Kinds.Where(id => Def(id).Category != VehicleCategory.Atv))
                Assert.Greater(HandlingRules.TipsAt(Def(id)), HandlingRules.SideGrip * Def(id).TyreGrip, id);
            Assert.Less(HandlingRules.TipsAt(Def("van")), HandlingRules.TipsAt(Def("sedan")), "a van is nearer to it");
        }

        [Test]
        public void HalfThrottle_ShiftsEarlier_AndDoesNotHunt()
        {
            VehicleDefinition def = Def("sedan");
            float At(float throttle)
            {
                float speed = 0f;
                Run(def, RoadSurface.Asphalt, 0f, throttle, 20f, (box, t, v) => { if (speed == 0f && box.Gear == 2) speed = v; });
                return speed;
            }
            Assert.Less(At(0.4f), At(1f));
            foreach (float throttle in new[] { 0.25f, 0.5f, 0.75f })
            {
                int last = 1, shifts = 0;
                Run(def, RoadSurface.Asphalt, 0f, throttle, 60f, (box, t, v) => { if (box.Gear != last) shifts++; last = box.Gear; });
                Assert.LessOrEqual(shifts, DrivetrainRules.Gears - 1, $"throttle {throttle}");
            }
        }

        [Test]
        public void TheEngine_IdlesRevsAndGoesOut()
        {
            VehicleDefinition def = Def("sedan");
            var box = new Gearbox(def);
            for (int i = 0; i < 100; i++) box.Step(0f, 0f, true, false, 0.02f, out _);
            Assert.AreEqual(DrivetrainRules.Idle(def), box.Rpm, 20f);
            Assert.AreEqual(0f, box.Revs, 0.01f);
            float pull = 0f;
            for (int i = 0; i < 50; i++) pull = box.Step(0f, 1f, true, false, 0.02f, out _);
            Assert.Greater(box.Rpm, 1500f, "it revs against the clutch");
            Assert.Greater(pull, 0f);
            for (int i = 0; i < 50; i++) pull = box.Step(-20f, -1f, true, true, 0.02f, out _);
            Assert.AreEqual(-1, box.Gear);
            Assert.Less(pull, 0f, "backwards");
            // Off the pedal at speed the engine holds it back.
            for (int i = 0; i < 100; i++) box.Step(500f, 0f, true, false, 0.02f, out _);
            box.Step(500f, 0f, true, false, 0.02f, out float holding);
            Assert.Greater(holding, 0f);
            for (int i = 0; i < 200; i++) box.Step(0f, 1f, false, false, 0.02f, out _);
            Assert.AreEqual(0f, box.Rpm);
        }

        [Test]
        public void Ground_MattersMost_WhenItIsWetOrLoose()
        {
            foreach (RoadSurface s in Enum.GetValues(typeof(RoadSurface)))
            {
                Assert.That(SurfaceRules.Grip(s, 0f), Is.InRange(0.3f, 1f), s.ToString());
                if (s != RoadSurface.Asphalt) Assert.Less(SurfaceRules.Grip(s, 0f), SurfaceRules.Grip(RoadSurface.Asphalt, 0f), s.ToString());
                if (s != RoadSurface.Sand) Assert.Less(SurfaceRules.Grip(s, 1f), SurfaceRules.Grip(s, 0f), s + " wet");
                if (s != RoadSurface.Asphalt) Assert.Greater(SurfaceRules.Rolling(s), SurfaceRules.Rolling(RoadSurface.Asphalt));
            }
            float dry = HandlingRules.StoppingMetres(50f / 3.6f, SurfaceRules.Grip(RoadSurface.Asphalt, 0f)), wet = HandlingRules.StoppingMetres(50f / 3.6f, SurfaceRules.Grip(RoadSurface.Asphalt, 1f));
            Assert.That(dry, Is.InRange(6f, 12f), "50 km/h to nothing on a dry road");
            Assert.Greater(wet, dry * 1.2f);
            // On soaked grass the sedan digs itself in where the pickup drives on.
            float sedan = Run(Def("sedan"), RoadSurface.Grass, 1f, 1f, 8f), pickup = Run(Def("pickup"), RoadSurface.Grass, 1f, 1f, 8f);
            Assert.Less(sedan, Run(Def("sedan"), RoadSurface.Asphalt, 0f, 1f, 8f) * 0.8f);
            Assert.Greater(pickup, sedan);
            Assert.Greater(sedan, 3f, "but it does get along");
        }

        [Test]
        public void Steering_FollowsTheSpeed_AndTheHandsTakeTime()
        {
            Assert.AreEqual(32f, HandlingRules.SteerLimit(32f, 1f, 1f, 2.7f));
            float last = 33f;
            for (float v = 2f; v <= 36f; v += 2f)
            {
                float angle = HandlingRules.SteerLimit(32f, v, 1f, 2.7f);
                Assert.LessOrEqual(angle, last, $"at {v} m/s");
                Assert.Greater(angle, 3.5f);
                last = angle;
            }
            Assert.Less(HandlingRules.SteerLimit(32f, 20f, 0.45f, 2.7f), HandlingRules.SteerLimit(32f, 20f, 1f, 2.7f), "less on slippery ground");

            float at = 0f;
            int steps = 0;
            for (; at < 1f && steps < 200; steps++) at = HandlingRules.Steer(at, 1f, 0.02f);
            Assert.That(steps * 0.02f, Is.InRange(0.2f, 0.45f), "to full lock");
            int home = 0;
            for (; at > 0f && home < 200; home++) at = HandlingRules.Steer(at, 0f, 0.02f);
            Assert.Less(home, steps, "it comes back faster");
            Assert.AreEqual(0f, at);
            Assert.AreEqual(0.4f, HandlingRules.Steer(0.39f, 0.4f, 0.02f), 1e-6, "a stick held half over stays half over");
        }

        [Test]
        public void Brakes_LetASlidingWheelGo_ButNotOnAStandingCar_OrAQuad()
        {
            Assert.AreEqual(1f, HandlingRules.Brake(true, 0.1f, 15f));
            Assert.Less(HandlingRules.Brake(true, -0.8f, 15f), 0.5f);
            Assert.AreEqual(1f, HandlingRules.Brake(true, 0.8f, 0.5f), "it holds at the last");
            Assert.AreEqual(1f, HandlingRules.Brake(false, 0.8f, 15f), "a quad bike locks its wheels");
            Assert.Less(HandlingRules.Drive(true, 0.9f), 1f);
            Assert.AreEqual(1f, HandlingRules.Drive(true, 0.1f));
        }
    }
}
