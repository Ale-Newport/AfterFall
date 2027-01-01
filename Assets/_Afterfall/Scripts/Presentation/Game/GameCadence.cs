using UnityEngine;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine.LowLevel;
using Stopwatch = System.Diagnostics.Stopwatch;
#endif

namespace Afterfall.Presentation
{
    /// <summary>A frame that ran long has already paid for its entire interval.</summary>
    internal struct FrameDeadline
    {
        private long _next;

        internal long Remaining(long now) => _next > now ? _next - now : 0;

        internal void Started(long now, long interval)
        {
            // Carry small wakeup errors forward. Rebase after a stall so a
            // late frame cannot start a series of back-to-back presentations.
            if (_next == 0 || now - _next > interval / 4) _next = now;
            _next += interval;
        }
    }

    /// <summary>Leave room in the render queue when work repeatedly takes more than 12.5 ms.</summary>
    internal struct RenderPressure
    {
        private int _recent, _hold;
        internal bool Sharing => _hold > 0;

        internal void Observe(double workMs)
        {
            // Count work between release and the next request, excluding our own wait.
            // A single slow frame (for instance a scene cut) cannot engage the limit.
            _recent = ((_recent << 1) | (workMs > 12.5 ? 1 : 0)) & 255;
            if ((_recent & (_recent - 1)) != 0) _hold = 40;
            else if (_hold > 0) _hold--;
        }
    }

    /// <summary>One frame limit shared by gameplay, the menu and the uncapped profiling views.</summary>
    internal static class GameCadence
    {
        // The tour reads these values on the same thread, before the next
        // TimeUpdate. No callback, logging or allocation on the timed path.
        internal static double Entered { get; private set; }
        internal static double Released { get; private set; }
        internal static double RequestedMs { get; private set; }
        internal static double LoopEnd { get; private set; }
        internal static int TimerInterruptions { get; private set; }
        internal static bool Precise { get; private set; }
        internal static bool SharedInterval { get; private set; }
        private static RenderPressure _pressure;

        internal static int Target
        {
            get
            {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
                if (_installed) return _limit;
#endif
                return Application.targetFrameRate;
            }
            set
            {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
                if (_installed)
                {
                    _limit = value;
                    _clock = default;
                    _pressure = default;
                    return;
                }
#endif
                Application.targetFrameRate = value;
            }
        }

#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        private static bool _installed;
        private static bool _fixedLimit;
        private static int _limit;
        private static FrameDeadline _clock;

        [StructLayout(LayoutKind.Sequential)]
        private struct Timespec
        {
            internal long Seconds, Nanoseconds;
        }

        private const string SystemLibrary = "/usr/lib/libSystem.B.dylib";
        private static int _queue = -1;
        private static int _consecutiveFailures;

        // Darwin sys/event.h, kevent64_s has identical layout on arm64 and x64.
        [StructLayout(LayoutKind.Sequential)]
        private struct Event
        {
            public ulong Identifier;
            public short Filter;
            public ushort Flags;
            public uint Options;
            public long Data;
            public ulong User, Extension0, Extension1;
        }

        [DllImport(SystemLibrary)]
        private static extern int kqueue();
        [DllImport(SystemLibrary)]
        private static extern int kevent64(int queue, ref Event change, int changes, out Event result, int results, uint flags, ref Timespec timeout);
        [DllImport(SystemLibrary)]
        private static extern int close(int fd);
        [DllImport(SystemLibrary)]
        private static extern int nanosleep(ref Timespec delay, System.IntPtr remaining);

        private static void CloseTimer()
        {
            if (_queue >= 0) close(_queue);
            _queue = -1;
            Precise = false;
        }

        private static void Wait(long nanoseconds)
        {
            var delay = new Timespec { Nanoseconds = nanoseconds };
            if (_queue < 0)
            {
                nanosleep(ref delay, System.IntPtr.Zero);
                return;
            }
            // A relative one-shot with minimum coalescing. Bound the syscall
            // even if the event fails. Never pay a second wait on this frame.
            const ushort addOnce = 0x0001 | 0x0010, error = 0x4000;
            const uint ns = 0x04, critical = 0x20;
            var timer = new Event { Identifier = 1, Filter = -7, Flags = addOnce, Options = ns | critical, Data = nanoseconds };
            delay.Nanoseconds += 1000000;
            int count = kevent64(_queue, ref timer, 1, out Event result, 1, 0, ref delay);
            if (count == 1 && (result.Flags & error) == 0)
            {
                _consecutiveFailures = 0;
                return;
            }
            // A signal or a timeout can leave an armed event behind. Discard
            // the queue, but don't disable precise waits for the whole session
            // after one interruption. A rejected timer uses the fallback.
            CloseTimer();
            TimerInterruptions++;
            if (count <= 0 && ++_consecutiveFailures < 3)
            {
                _queue = kqueue();
                Precise = _queue >= 0;
            }
        }

        internal static void Install()
        {
            if (_installed || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-engine-timer") >= 0) return;
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var parts = loop.subSystemList;
            int before = System.Array.FindIndex(parts, s => s.type == typeof(UnityEngine.PlayerLoop.TimeUpdate));
            if (before < 0) return;
            var time = parts[before].subSystemList;
            if (time == null) return;
            var next = new PlayerLoopSystem[time.Length + 1];
            next[0] = new PlayerLoopSystem { type = typeof(GameCadence), updateDelegate = BeginFrame };
            System.Array.Copy(time, 0, next, 1, time.Length);
            parts[before].subSystemList = next;
            // Only instrument the end of the player loop on a scripted tour.
            // This separates the engine's frame tail from a late next callback.
            int end = System.Array.FindIndex(parts, s => s.type == typeof(UnityEngine.PlayerLoop.PostLateUpdate));
            if (end >= 0 && AutoTour.RequestedDirectory() != null && parts[end].subSystemList != null)
            {
                var last = parts[end].subSystemList;
                System.Array.Resize(ref last, last.Length + 1);
                last[last.Length - 1] = new PlayerLoopSystem
                {
                    type = typeof(GameCadence), updateDelegate = () => LoopEnd = Time.realtimeSinceStartupAsDouble
                };
                parts[end].subSystemList = last;
            }
            PlayerLoop.SetPlayerLoop(loop);
            _consecutiveFailures = TimerInterruptions = 0;
            string[] args = System.Environment.GetCommandLineArgs();
            _fixedLimit = System.Array.IndexOf(args, "-afterfall-fixed-limit") >= 0;
            if (System.Array.IndexOf(args, "-afterfall-coalesced-timer") < 0)
                _queue = kqueue();
            Precise = _queue >= 0;
            // The player normally schedules the next update from an AppKit
            // timer. Use a single clock before Unity samples the frame delta.
            _limit = Application.targetFrameRate;
            Application.targetFrameRate = -1;
            _installed = true;
        }

        internal static void Remove()
        {
            if (!_installed) return;
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var parts = loop.subSystemList;
            for (int i = 0; i < parts.Length; i++)
            {
                var type = parts[i].type;
                if (type != typeof(UnityEngine.PlayerLoop.TimeUpdate) && type != typeof(UnityEngine.PlayerLoop.PostLateUpdate)) continue;
                if (parts[i].subSystemList != null)
                    parts[i].subSystemList = System.Array.FindAll(parts[i].subSystemList, s => s.type != typeof(GameCadence));
            }
            PlayerLoop.SetPlayerLoop(loop);
            _installed = false;
            CloseTimer();
            Entered = Released = RequestedMs = LoopEnd = 0;
            _clock = default;
            _pressure = default;
            Application.targetFrameRate = _limit;
        }

        private static void BeginFrame()
        {
            double previous = Released;
            Entered = Released = Time.realtimeSinceStartupAsDouble;
            RequestedMs = 0;
            SharedInterval = false;
            if (_limit <= 0 || QualitySettings.vSyncCount > 0)
            {
                _clock = default;
                _pressure = default;
                return;
            }
            // The deadline already armed determines this interval. New
            // pressure changes only the following one.
            SharedInterval = _pressure.Sharing;
            if (!_fixedLimit && _limit == 120 && previous > 0)
                _pressure.Observe((Entered - previous) * 1000);
            long now = Stopwatch.GetTimestamp();
            long ticks = _clock.Remaining(now);
            if (ticks > 0)
            {
                RequestedMs = ticks * 1000.0 / Stopwatch.Frequency;
                Wait(ticks * 1000000000L / Stopwatch.Frequency);
                now = Stopwatch.GetTimestamp();
                Released = Time.realtimeSinceStartupAsDouble;
            }
            _clock.Started(now, Stopwatch.Frequency / (_pressure.Sharing ? 80 : _limit));
        }
#endif
    }
}
