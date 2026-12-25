using System;
using System.Collections.Generic;
using Afterfall.Core;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Every simulation test fails on the first exception a system throws; the game isolates it instead.</summary>
    [SetUpFixture]
    public sealed class StrictSimulation
    {
        [OneTimeSetUp]
        public void Strict() => TickScheduler.ThrowOnFailure = true;

        [OneTimeTearDown]
        public void Relax() => TickScheduler.ThrowOnFailure = false;
    }

    public sealed class SchedulerFaultTests
    {
        private sealed class Counting : ISimulationSystem
        {
            public int Ticks;
            public bool Throws;
            public Counting(string name) => Name = name;
            public string Name { get; }

            public void Tick(double dt)
            {
                Ticks++;
                if (Throws) throw new InvalidOperationException("broken");
            }
        }

        [Test]
        public void AFaultySystem_DoesNotStopTheOthers_AndRestsAfterRepeatedFailures()
        {
            TickScheduler.ThrowOnFailure = false;
            try
            {
                var bad = new Counting("bad") { Throws = true };
                var good = new Counting("good");
                var scheduler = new TickScheduler();
                scheduler.Register(bad, 10);
                scheduler.Register(good, 10);
                int reported = 0;
                scheduler.SystemFailed += (e, ex) => reported++;
                for (int i = 0; i < 400; i++) scheduler.Advance(0.1);
                Assert.That(good.Ticks, Is.InRange(399, 400), "The healthy system keeps its rate");
                Assert.That(bad.Ticks, Is.InRange(TickScheduler.FailuresBeforeSuspend, 3 * TickScheduler.FailuresBeforeSuspend), "The faulty one rests between attempts");
                Assert.That(reported, Is.EqualTo(bad.Ticks));
                Assert.That(scheduler.Entries[0].LastError, Is.TypeOf<InvalidOperationException>());
                var phases = new Dictionary<string, double>();
                scheduler.StorePhases(phases);
                Assert.That(phases.Keys, Is.EquivalentTo(new[] { "bad", "good" }));

                bad.Throws = false;
                int before = bad.Ticks;
                for (int i = 0; i < 400; i++) scheduler.Advance(0.1);
                Assert.That(bad.Ticks, Is.GreaterThan(before + 50), "It is given another chance once the fault is gone");
            }
            finally
            {
                TickScheduler.ThrowOnFailure = true;
            }
        }
    }
}
