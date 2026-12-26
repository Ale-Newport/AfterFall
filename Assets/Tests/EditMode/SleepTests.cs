using System;
using System.Collections.Generic;
using System.Diagnostics;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Sleeping: where and how well, why not, how a night goes by, and what wakes the survivor.</summary>
    public sealed class SleepTests
    {
        private static GameSession Tired(float fatigue = 80f, int seed = 12345)
        {
            GameSession s = ConditionTests.Calm(seed);
            s.Player.EnsureCondition().Fatigue = fatigue;
            s.Player.Vitals.Hunger = s.Player.Vitals.Thirst = 100f;
            return s;
        }

        /// <summary>Sleeps on until something ends it; false when nothing did within <paramref name="hours"/> game hours.</summary>
        private static bool UntilAwake(GameSession s, double hours, bool warm = true)
        {
            for (double t = 0, end = hours * s.World.Clock.SecondsPerGameHour; t < end && s.Asleep; t += 0.25)
            {
                if (warm) s.Player.Vitals.Warmth = 80f;
                s.Update(0.25);
            }
            return !s.Asleep;
        }

        private static SurvivorWoke Woken(GameSession s, Action during, double hours = 13, bool warm = true)
        {
            SurvivorWoke woke = null;
            using (s.Events.Subscribe<SurvivorWoke>(w => woke = w))
            {
                OpResult r = s.GoToSleep(s.SpotHere(), 8);
                Assert.IsTrue(r.Ok, r.Message);
                during?.Invoke();
                UntilAwake(s, hours, warm);
            }
            return woke;
        }

        [Test]
        public void ANightInABed_RestsTheSurvivor_AndTimePasses()
        {
            GameSession s = Tired(72f);
            Structure bed = TestSupport.Build(s.World, "bed", s.Player.Position + new Vec3(1f, 0f, 0f));
            double from = s.World.Clock.GameHours;
            float hunger = s.Player.Vitals.Hunger;
            SurvivorWoke woke = null;
            s.Events.Subscribe<SurvivorWoke>(w => woke = w);
            Assert.AreEqual("Simple Bed", s.NameOf(s.SpotOn(bed)));
            Assert.AreEqual("Floor", s.NameOf(s.SpotHere()));
            OpResult r = s.GoToSleep(s.SpotOn(bed), 0);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsTrue(s.Asleep);
            Assert.IsTrue(UntilAwake(s, 13));
            Assert.IsNotNull(woke);
            Assert.IsFalse(woke.Disturbed, woke.Reason);
            Assert.AreEqual("You wake up rested.", woke.Reason);
            Assert.Less(s.Player.Condition.Fatigue, SleepRules.NotTired);
            double slept = s.World.Clock.GameHours - from;
            Assert.That(slept, Is.InRange(6.0, 12.1), "a day's fatigue takes a night");
            Assert.AreEqual(slept, woke.Hours, 0.1);
            Assert.Less(s.Player.Vitals.Hunger, hunger, "the body lives on in its sleep");
            Assert.AreEqual(bed.Id, s.Player.SpawnStructureId, "whoever sleeps in a bed wakes up there after a death as well");
        }

        [Test]
        public void ABedRestsBetterThanAFloor()
        {
            Assert.Greater(SleepRules.Comfort(SleepPlace.Bed), SleepRules.Comfort(SleepPlace.Sofa));
            Assert.Greater(SleepRules.Comfort(SleepPlace.Sofa), SleepRules.Comfort(SleepPlace.CarSeat));
            Assert.Greater(SleepRules.Comfort(SleepPlace.CarSeat), SleepRules.Comfort(SleepPlace.Floor));
            float good = SleepRules.Quality(SleepPlace.Bed, 1f, true, 20f, 0f, 0f, 0f, false, false);
            Assert.Greater(good, SleepRules.Quality(SleepPlace.Bed, 1f, true, 5f, 0f, 0f, 0f, false, false), "the cold");
            Assert.Greater(good, SleepRules.Quality(SleepPlace.Bed, 1f, true, 20f, 1f, 0f, 0f, false, false), "wet clothes");
            Assert.Greater(good, SleepRules.Quality(SleepPlace.Bed, 1f, true, 20f, 0f, 50f, 0f, false, false), "pain");
            Assert.AreEqual(SleepRules.Quality(SleepPlace.Bed, 1f, true, 20f, 0f, 0f, 0f, false, true), SleepRules.Quality(SleepPlace.Bed, 1f, true, 20f, 0f, 50f, 80f, false, true), "a pill sees to both");
            Assert.Greater(SleepRules.HoursToRest(80f, 0.4f), SleepRules.HoursToRest(80f, 1f));
            Assert.LessOrEqual(SleepRules.HoursToRest(100f, 0.2f), SleepRules.MaxHours);
        }

        [Test]
        public void EveryRefusal_SaysWhy()
        {
            GameSession s = Tired();
            SleepSpot here = s.SpotHere();
            Assert.IsTrue(s.CanSleep(here).Ok, s.CanSleep(here).Message);
            void No(string code, Action set, Action undo)
            {
                set();
                OpResult r = s.CanSleep(here);
                Assert.IsFalse(r.Ok, code);
                Assert.AreEqual(code, r.Code);
                Assert.IsNotEmpty(r.Message);
                Assert.IsFalse(s.GoToSleep(here, 8).Ok);
                Assert.IsFalse(s.Asleep);
                undo();
                Assert.IsTrue(s.CanSleep(here).Ok, code + " undone: " + s.CanSleep(here).Message);
            }
            ConditionState c = s.Player.Condition;
            SurvivalState v = s.Player.Vitals;
            No("not_tired", () => c.Fatigue = 5f, () => c.Fatigue = 80f);
            No("panic", () => c.Panic = 60f, () => c.Panic = 0f);
            No("cold", () => v.Warmth = 10f, () => v.Warmth = 90f);
            No("bleeding", () => WoundRules.Inflict(v, WoundKind.Cut, "chest"), () => v.Wounds.Clear());
            No("rain", () => s.Weather.ForceFront(WeatherKind.Rain, 5, true), () => s.Weather.ForceFront(WeatherKind.Clear, 100, true));
            No("danger", () => ConditionTests.Infected(s, new Vec3(20f, 0f, 0f)).Mode = ZombieMode.Chase, () => s.World.Zombies.Clear());
            No("danger", () => ConditionTests.Infected(s, new Vec3(7f, 0f, 0f)), () => s.World.Zombies.Clear());
            here = new SleepSpot { Place = SleepPlace.Sofa, Position = s.Player.Position + new Vec3(30f, 0f, 0f) };
            Assert.AreEqual("too_far", s.CanSleep(here).Code);
            here = new SleepSpot { Place = SleepPlace.CarSeat, Position = s.Player.Position };
            Assert.AreEqual("vehicle", s.CanSleep(here).Code);
        }

        [Test]
        public void TooMuchPain_KeepsAwake_UntilAPainkiller()
        {
            GameSession s = Tired();
            SurvivalState v = s.Player.Vitals;
            WoundRules.Inflict(v, WoundKind.Fracture, "left leg");
            WoundRules.Inflict(v, WoundKind.Fracture, "right arm");
            Assert.AreEqual("pain", s.CanSleep(s.SpotHere()).Code);
            s.Player.Condition.SleepAidHours = 8f;
            Assert.IsTrue(s.CanSleep(s.SpotHere()).Ok);
        }

        [Test]
        public void DangerWakesTheSurvivor_BeforeItReachesThem()
        {
            GameSession s = Tired();
            ZombieState z = null;
            SurvivorWoke woke = Woken(s, () =>
            {
                z = ConditionTests.Infected(s, new Vec3(45f, 0f, 0f));
                z.Mode = ZombieMode.Chase;
                z.LastKnownTarget = s.Player.Position;
                z.TimeSinceSeen = 0f;
            });
            Assert.IsNotNull(woke);
            Assert.IsTrue(woke.Disturbed);
            Assert.Greater(Vec3.Distance(z.Position, s.Player.Position), 5f, "with time left to get up");
            Assert.AreEqual(s.Player.Vitals.MaxHealth, s.Player.Vitals.Health, 5f);
        }

        [Test]
        public void ShotsPainRainAndThirst_WakeTheSurvivor()
        {
            GameSession s = Tired();
            SurvivorWoke woke = Woken(s, () => s.EmitNoise(s.Player.Position + new Vec3(40f, 0f, 0f), 120f, "gunshot"));
            Assert.AreEqual("A loud noise wakes you.", woke.Reason);

            s = Tired();
            woke = Woken(s, () => s.DamagePlayer(5f, "a test"));
            Assert.IsTrue(woke.Disturbed);

            s = Tired();
            woke = Woken(s, () => s.Weather.ForceFront(WeatherKind.Rain, 5, true));
            Assert.AreEqual("Rain wakes you.", woke.Reason);

            s = Tired();
            woke = Woken(s, () => s.Player.Vitals.Thirst = 5.5f);
            Assert.IsTrue(woke.Disturbed);
            StringAssert.Contains("throat", woke.Reason);

            s = Tired();
            woke = Woken(s, () => s.WakeUp("You wake up.", false));
            Assert.IsFalse(woke.Disturbed);
            s.WakeUp("again", false);
            Assert.AreEqual("You wake up.", woke.Reason);
        }

        [Test]
        public void DyingInTheSleep_EndsIt()
        {
            GameSession s = Tired();
            Assert.IsTrue(s.GoToSleep(s.SpotHere(), 8).Ok);
            s.DamagePlayer(1000f, "a test");
            s.Update(0.1);
            Assert.IsFalse(s.Asleep);
            Assert.IsTrue(s.Player.Vitals.IsDead);
            Assert.AreEqual("dead", s.CanSleep(s.SpotHere()).Code);
        }

        [Test]
        public void WithoutTheNeed_SleepOnlyPassesTheTime()
        {
            GameSession s = Tired(0f);
            s.World.Settings.SleepNeeded = false;
            s.Player.Condition = null;
            double from = s.World.Clock.GameHours;
            Assert.IsTrue(s.GoToSleep(s.SpotHere(), 3).Ok);
            Assert.IsTrue(UntilAwake(s, 4));
            Assert.AreEqual(3.0, s.World.Clock.GameHours - from, 0.1);
            Assert.AreEqual(0f, s.Player.Condition?.Fatigue ?? 0f);
        }

        [Test]
        public void ACreativeSurvivor_CanPassTheTime_WithoutTiring()
        {
            GameSession s = Tired(50f);
            s.World.Settings.Mode = GameMode.Creative;
            s.World.Settings.CreativeInvulnerable = true;
            TestSupport.Run(s, 1, 0.25);
            Assert.IsNull(s.Player.Condition);
            Assert.IsFalse(s.SleepNeeded);
            Assert.IsTrue(s.CanSleep(s.SpotHere()).Ok);
        }

        /// <summary>The night has to run at 130 times the clock: 13 seconds of simulation in every tenth of a second.</summary>
        [Test]
        public void ANightInNorthbridge_KeepsUpWithTheClock()
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            GameSession s = NewGameFactory.Create(TestSupport.Content, 20261107, settings);
            // In the central square, with its market, its people, and thirty infected in the streets around.
            s.Player.Position = s.World.Layout.Ground(857, 7063);
            s.Streaming.Warm(s.Player.Position);
            for (int i = 0; i < 30; i++)
            {
                double a = i * Math.PI * 2 / 30;
                float r = 60f + i % 5 * 20f;
                s.Zombies.Spawn(s.World.Layout.Ground(857 + (float)Math.Cos(a) * r, 7063 + (float)Math.Sin(a) * r), "wanderer", DeterministicRandom.Derive(i, "night"));
            }
            s.Weather.ForceFront(WeatherKind.Clear, 200, true);
            s.World.Clock.Advance((22.0 - s.World.Clock.Hours24) * s.World.Clock.SecondsPerGameHour);
            s.Player.EnsureCondition().Fatigue = 90f;
            s.Player.Vitals.Hunger = s.Player.Vitals.Thirst = 100f;
            var ms = new List<double>();
            var sw = new Stopwatch();
            int nights = 0, woken = 0;
            s.Events.Subscribe<SurvivorWoke>(_ => woken++);
            double end = s.World.Clock.GameHours + 8;
            while (s.World.Clock.GameHours < end)
            {
                if (!s.Asleep && s.CanSleep(s.SpotHere()).Ok && s.GoToSleep(s.SpotHere(), 8).Ok) nights++;
                s.Player.Vitals.Warmth = 80f;
                s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
                s.Player.Condition.Fatigue = Math.Max(s.Player.Condition.Fatigue, 40f);
                sw.Restart();
                s.Update(0.25);
                ms.Add(sw.Elapsed.TotalMilliseconds);
            }
            double total = 0;
            foreach (double m in ms) total += m;
            ms.Sort();
            string report = $"8 h in Northbridge: {ms.Count} slices, {total / 1000.0:0.0} s in all, median {ms[ms.Count / 2]:0.00} ms, 95% {ms[ms.Count * 95 / 100]:0.00} ms, worst {ms[ms.Count - 1]:0.0} ms, slept {nights} times, woke {woken} times, {s.World.Zombies.Count} infected, {s.World.Colonists.Count} people, {s.World.Structures.Count} structures";
            TestContext.WriteLine(report);
            Console.WriteLine(report);
            Assert.Less(ms[ms.Count / 2], 2.0, "a slice must leave room for several in a frame");
        }
    }
}
