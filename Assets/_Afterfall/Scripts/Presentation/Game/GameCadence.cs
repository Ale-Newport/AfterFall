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

    /// <summary>One frame limit shared by gameplay, the menu and the uncapped profiling views.</summary>
    internal static class GameCadence
    {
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
                    return;
                }
#endif
                Application.targetFrameRate = value;
            }
        }

#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        private static bool _installed;
        private static int _limit;
        private static FrameDeadline _clock;

        [StructLayout(LayoutKind.Sequential)]
        private struct Timespec
        {
            internal long Seconds, Nanoseconds;
        }

        [DllImport("/usr/lib/libSystem.B.dylib")]
        private static extern int nanosleep(ref Timespec delay, System.IntPtr remaining);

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
            PlayerLoop.SetPlayerLoop(loop);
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
            int before = System.Array.FindIndex(parts, s => s.type == typeof(UnityEngine.PlayerLoop.TimeUpdate));
            if (before >= 0 && parts[before].subSystemList != null)
                parts[before].subSystemList = System.Array.FindAll(parts[before].subSystemList, s => s.type != typeof(GameCadence));
            PlayerLoop.SetPlayerLoop(loop);
            _installed = false;
            _clock = default;
            Application.targetFrameRate = _limit;
        }

        private static void BeginFrame()
        {
            if (_limit <= 0 || QualitySettings.vSyncCount > 0)
            {
                _clock = default;
                return;
            }
            long now = Stopwatch.GetTimestamp();
            long ticks = _clock.Remaining(now);
            if (ticks > 0)
            {
                var delay = new Timespec { Nanoseconds = ticks * 1000000000L / Stopwatch.Frequency };
                nanosleep(ref delay, System.IntPtr.Zero);
                now = Stopwatch.GetTimestamp();
            }
            _clock.Started(now, Stopwatch.Frequency / _limit);
        }
#endif
    }
}
