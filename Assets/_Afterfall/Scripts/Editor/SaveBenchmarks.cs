using System;
using System.Diagnostics;
using System.IO;
using Afterfall.Persistence;
using Afterfall.Presentation;
using UnityEngine;

namespace Afterfall.EditorTools
{
    public static class SaveBenchmarks
    {
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Requires an isolated batch editor.");
            string input = File.ReadAllText(Environment.GetEnvironmentVariable("AFTERFALL_BENCHMARK_SAVE"));
            var content = GameBootstrap.LoadContent(out string error);
            if (content == null) throw new InvalidOperationException(error);
            var world = SaveSerializer.Deserialize(input, content, null);
            for (int pass = 0; pass < 4; pass++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                var clock = Stopwatch.StartNew();
                string text = SaveSerializer.Serialize(world, "bench", 0);
                double writeMs = clock.Elapsed.TotalMilliseconds;
                long writeBytes = GC.GetAllocatedBytesForCurrentThread() - before;
                clock.Restart();
                var restored = SaveSerializer.Deserialize(text, content, null);
                clock.Stop();
                if (!restored.SeededChunks.SetEquals(world.SeededChunks) || restored.Structures.Count != world.Structures.Count ||
                    restored.Vehicles.Count != world.Vehicles.Count) throw new InvalidDataException("Basin state counts changed.");
                UnityEngine.Debug.Log($"[Save benchmark] pass={pass} structures={world.Structures.Count} chars={text.Length} writeMs={writeMs:F1} restoreMs={clock.Elapsed.TotalMilliseconds:F1} writeAllocated={writeBytes}");
            }
        }
    }
}
