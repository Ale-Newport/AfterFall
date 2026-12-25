using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Afterfall.Core
{
    /// <summary>A simulation system advanced with a fixed timestep by <see cref="TickScheduler"/>.</summary>
    public interface ISimulationSystem
    {
        string Name { get; }
        void Tick(double dt);
    }

    /// <summary>
    /// Runs simulation systems at independent fixed frequencies (e.g. survival at 10 Hz,
    /// machines at 4 Hz, the threat director at 0.5 Hz) using time accumulation, so results
    /// do not depend on rendering frame rate and nothing requires an active GameObject.
    /// </summary>
    public sealed class TickScheduler
    {
        /// <summary>Upper bound on catch-up steps per Advance to avoid a spiral of death after a hitch.</summary>
        public const int MaxStepsPerAdvance = 8;

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly Stopwatch _stopwatch = new Stopwatch();

        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>Simulated time dropped because a system could not catch up (diagnostics).</summary>
        public double DroppedSeconds { get; private set; }

        /// <summary>Failures in a row after which a system rests for <see cref="SuspendSeconds"/> of simulated time.</summary>
        public const int FailuresBeforeSuspend = 10;

        public const double SuspendSeconds = 30.0;

        /// <summary>
        /// Raised each time a system throws. The exception stops only that system's tick: the systems
        /// registered after it still run, so one faulty system never freezes the rest of the world.
        /// </summary>
        public event Action<Entry, Exception> SystemFailed;

        /// <summary>Tests set this so that a throwing system fails them at once instead of being isolated.</summary>
        public static bool ThrowOnFailure { get; set; }

        public void Register(ISimulationSystem system, double hz)
        {
            if (system == null) throw new ArgumentNullException(nameof(system));
            if (hz <= 0) throw new ArgumentOutOfRangeException(nameof(hz));
            _entries.Add(new Entry(system, 1.0 / hz));
        }

        /// <summary>
        /// Copies each system's progress toward its next tick into <paramref name="phases"/> (keyed by
        /// system name). Stored in the world and saved, so a loaded game ticks every system at the
        /// same moments as the game that was saved.
        /// </summary>
        public void StorePhases(IDictionary<string, double> phases)
        {
            foreach (Entry e in _entries) phases[e.System.Name] = e.Accumulator;
        }

        /// <summary>Restores phases written by <see cref="StorePhases"/>; unknown or missing names keep zero.</summary>
        public void RestorePhases(IReadOnlyDictionary<string, double> phases)
        {
            foreach (Entry e in _entries)
                if (phases.TryGetValue(e.System.Name, out double a) && a >= 0 && a < e.Interval) e.Accumulator = a;
        }

        public void Advance(double dt)
        {
            if (dt <= 0) return;
            foreach (Entry e in _entries)
            {
                if (e.SuspendedFor > 0.0)
                {
                    e.SuspendedFor -= dt;
                    continue;
                }
                e.Accumulator += dt;
                int steps = 0;
                while (e.Accumulator >= e.Interval && steps < MaxStepsPerAdvance)
                {
                    e.Accumulator -= e.Interval;
                    steps++;
                    _stopwatch.Restart();
                    try
                    {
                        e.System.Tick(e.Interval);
                        e.FailuresInARow = 0;
                    }
                    catch (Exception ex) when (!ThrowOnFailure)
                    {
                        e.RecordFailure(ex);
                        SystemFailed?.Invoke(e, ex);
                        if (e.FailuresInARow >= FailuresBeforeSuspend)
                        {
                            e.FailuresInARow = 0;
                            e.SuspendedFor = SuspendSeconds;
                            break;
                        }
                    }
                    _stopwatch.Stop();
                    e.RecordTiming(_stopwatch.Elapsed.TotalMilliseconds);
                }
                if (e.Accumulator >= e.Interval)
                {
                    double drop = e.Accumulator - (e.Accumulator % e.Interval);
                    DroppedSeconds += drop;
                    e.Accumulator -= drop;
                }
            }
        }

        public sealed class Entry
        {
            internal Entry(ISimulationSystem system, double interval)
            {
                System = system;
                Interval = interval;
            }

            public ISimulationSystem System { get; }
            public double Interval { get; }
            internal double Accumulator;
            internal double SuspendedFor;
            internal int FailuresInARow;

            /// <summary>Ticks that threw since the session started, and the last exception.</summary>
            public long Failures { get; private set; }

            public Exception LastError { get; private set; }

            internal void RecordFailure(Exception ex)
            {
                Failures++;
                FailuresInARow++;
                LastError = ex;
            }

            public long TickCount { get; private set; }
            public double LastTickMs { get; private set; }
            public double AverageTickMs { get; private set; }
            public double MaxTickMs { get; private set; }

            internal void RecordTiming(double ms)
            {
                TickCount++;
                LastTickMs = ms;
                AverageTickMs += (ms - AverageTickMs) / Math.Min(TickCount, 100);
                if (ms > MaxTickMs) MaxTickMs = ms;
            }
        }
    }
}
