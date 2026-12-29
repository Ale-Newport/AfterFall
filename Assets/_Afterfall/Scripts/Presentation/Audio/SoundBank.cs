using System;
using System.Collections.Generic;
using System.Threading;
using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Keeps the computed sounds. One worker below normal priority renders what is asked for, what is needed soonest first;
    /// the main thread only copies finished samples into the clips, a slice a frame. Long beds, engines and music are given
    /// back when nobody has used them for a while.
    /// </summary>
    public static class SoundBank
    {
        private sealed class Entry
        {
            public string Name;
            public SoundRecipe Recipe;
            public AudioClip Clip;

            /// <summary>Written by the worker, read by the main thread.</summary>
            public volatile SoundBuffer Rendered;

            public volatile bool Failed;
            public int Copied;
            public bool Ready;
            public float UsedAt;
            public int Order;
        }

        /// <summary>Samples copied into clips in one frame at most (about 0.1 ms).</summary>
        private const int PerFrame = 48000;

        /// <summary>A sound that is computed on demand is given up after this long without use (s).</summary>
        private const float KeepSeconds = 40f;

        private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private static readonly List<Entry> Queue = new List<Entry>();
        private static readonly List<Entry> Copying = new List<Entry>();
        private static readonly List<string> Old = new List<string>();
        private static readonly HashSet<string> Unknown = new HashSet<string>();
        private static readonly float[] Slice = new float[PerFrame];
        private static Thread _worker;
        private static volatile bool _stop;
        private static bool _emptied;
        private static int _order;
        private static float _nextSweep;
        private static AudioClip _nothing;

        /// <summary>Megabytes of samples held now, clips still waiting, and the longest time one frame spent copying (ms).</summary>
        public static float Megabytes { get; private set; }

        public static int Waiting => Copying.Count;
        internal static bool WorkerStopped => _worker == null || !_worker.IsAlive;
        public static float WorstCopyMs { get; private set; }

        /// <summary>What every game needs within its first minute; the worker does these first.</summary>
        private static readonly string[] First =
        {
            "click", "pickup", "complete", "alert", "warning", "step_dirt", "step_grass", "step_concrete", "step_wood", "step_asphalt", "door_wood_open", "door_wood_close", "swing_light", "swing_heavy",
            "swing_blade", "hit_blunt", "hit_blade", "hit_flesh", "player_hurt", "player_hurt_f", "groan", "infected_breath", "infected_snarl", "infected_growl", "zombie_attack", "zombie_death"
        };

        /// <summary>Starts the worker and asks for every short sound, the most common ones first.</summary>
        public static void Prepare()
        {
            // The clips outlive a game, so the device is watched also while none runs.
            AudioSettings.OnAudioConfigurationChanged -= OnDevice;
            AudioSettings.OnAudioConfigurationChanged += OnDevice;
            Renew();
            // The previous scene may have left requests for clips already in the cache.
            StartWorker();
            foreach (string name in First)
                foreach (string clip in SoundCatalogue.Names(SoundCatalogue.Find(name))) Want(clip);
            foreach (SoundRecipe r in SoundCatalogue.All)
                if (!r.OnDemand && !IsEngine(r.Name))
                    foreach (string clip in SoundCatalogue.Names(r)) Want(clip);
        }

        private static bool IsEngine(string name) => name.StartsWith("loop_engine_", StringComparison.Ordinal);

        /// <summary>The clip of a name. Its samples may still be on their way (<see cref="IsReady"/>).</summary>
        public static AudioClip Get(string name)
        {
            Entry e = Want(name);
            if (e != null) return e.Clip;
            if (_nothing == null) _nothing = AudioClip.Create("nothing", 441, 1, 44100, false);
            return _nothing;
        }

        /// <summary>Asks for a sound ahead of time.</summary>
        public static void Ask(string name) => Want(name);

        /// <summary>Whether all samples of a sound are there. Asks for it if nobody has.</summary>
        public static bool IsReady(string name)
        {
            Entry e = Want(name);
            return e == null || e.Ready || e.Failed;
        }

        public static SoundRecipe Recipe(string name) => Entries.TryGetValue(name, out Entry e) ? e.Recipe : SoundCatalogue.Find(name);

        private static Entry Want(string name)
        {
            if (Entries.TryGetValue(name, out Entry e) && e.Clip != null)
            {
                e.UsedAt = Time.unscaledTime;
                return e;
            }
            SoundRecipe r = SoundCatalogue.Find(name);
            if (r == null)
            {
                if (Unknown.Add(name)) Debug.LogError($"[Afterfall] There is no sound named {name}.");
                return null;
            }
            // "step" is asked for by its versions; the plain name stands for the first.
            e = new Entry { Name = name, Recipe = r, Clip = Empty(name, r), UsedAt = Time.unscaledTime, Order = _order++ };
            Entries[name] = e;
            Copying.Add(e);
            Megabytes += Size(e);
            lock (Queue)
            {
                Queue.Add(e);
                Monitor.Pulse(Queue);
            }
            StartWorker();
            return e;
        }

        private static AudioClip Empty(string name, SoundRecipe r) => AudioClip.Create(name, r.Frames, r.Channels, r.Rate, false);

        /// <summary>
        /// If the audio device is another one, what had been copied into clips went with the old one. Every sound gets an empty
        /// clip and is computed again in the order of the beginning; what was only kept for a while is given up. True if so.
        /// </summary>
        public static bool Renew()
        {
            if (!_emptied) return false;
            _emptied = false;
            Old.Clear();
            if (_nothing != null) UnityEngine.Object.Destroy(_nothing);
            _nothing = null;
            foreach (KeyValuePair<string, Entry> kv in Entries)
            {
                Entry e = kv.Value;
                if (e.Clip != null) UnityEngine.Object.Destroy(e.Clip);
                e.Clip = null;
                if (e.Ready && OnlyForAWhile(e) && Time.unscaledTime - e.UsedAt > 1f)
                {
                    Old.Add(kv.Key);
                    continue;
                }
                e.Clip = Empty(e.Name, e.Recipe);
                e.Copied = 0;
                // What was not in its clip yet is still in the worker's hands or waits to be copied.
                if (!e.Ready) continue;
                e.Ready = false;
                Copying.Add(e);
                lock (Queue) Queue.Add(e);
            }
            Forget();
            lock (Queue) Monitor.Pulse(Queue);
            StartWorker();
            return true;
        }

        private static void OnDevice(bool changed) => _emptied = true;

        private static bool OnlyForAWhile(Entry e) => e.Recipe.OnDemand || IsEngine(e.Name);

        private static float Size(Entry e) => e.Recipe.Frames * (float)e.Recipe.Channels * 4f / 1048576f;

        private static void StartWorker()
        {
            if (!WorkerStopped) return;
            _stop = false;
            _worker = new Thread(Work) { IsBackground = true, Name = "Sounds", Priority = System.Threading.ThreadPriority.BelowNormal };
            _worker.Start();
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Stop;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Stop;
#endif
        }

        /// <summary>Ends the worker (when the program or the editor's play mode ends).</summary>
        public static void Stop()
        {
            lock (Queue)
            {
                _stop = true;
                Monitor.Pulse(Queue);
            }
            // Let the current recipe finish before Mono unloads the domain. The worker needs no main-thread callbacks.
            _worker?.Join();
            _worker = null;
        }

        private static void Work()
        {
            while (!_stop)
            {
                Entry next = null;
                lock (Queue)
                {
                    while (!_stop && Queue.Count == 0) Monitor.Wait(Queue);
                    if (_stop) return;
                    // Short sounds before long ones, and in the order they were asked for.
                    for (int i = 0; i < Queue.Count; i++)
                        if (next == null || Before(Queue[i], next)) next = Queue[i];
                    if (next != null) Queue.Remove(next);
                }
                if (next == null) continue;
                try
                {
                    next.Rendered = next.Recipe.Render(next.Name);
                }
                catch (Exception ex)
                {
                    next.Failed = true;
                    Debug.LogError($"[Afterfall] The sound {next.Name} could not be computed: {ex}");
                }
            }
        }

        private static bool Before(Entry a, Entry b)
        {
            // What was asked for while playing (a line on the radio, a bed) comes before the stock of the beginning.
            if (a.Recipe.OnDemand != b.Recipe.OnDemand) return a.Recipe.OnDemand;
            return a.Order < b.Order;
        }

        /// <summary>Copies finished samples into their clips. Call it once a frame.</summary>
        public static void Pump()
        {
            int left = PerFrame;
            if (Copying.Count > 0)
            {
                float began = Time.realtimeSinceStartup;
                for (int i = 0; i < Copying.Count && left > 0;)
                {
                    Entry e = Copying[i];
                    if (e.Failed || e.Clip == null)
                    {
                        Copying.RemoveAt(i);
                        continue;
                    }
                    SoundBuffer b = e.Rendered;
                    if (b == null)
                    {
                        i++;
                        continue;
                    }
                    int channels = b.Channels, frames = b.Frames, slice = PerFrame / channels;
                    if (frames <= slice)
                    {
                        if (b.Samples.Length > left && left < PerFrame) break;
                        e.Clip.SetData(b.Samples, 0);
                        left -= b.Samples.Length;
                        e.Copied = frames;
                    }
                    else
                    {
                        if (left < PerFrame) break;
                        // The last slice lies at the end and overlaps the one before, so every copy has the same size.
                        int from = Math.Min(e.Copied, frames - slice);
                        Array.Copy(b.Samples, from * channels, Slice, 0, slice * channels);
                        e.Clip.SetData(Slice, from);
                        left = 0;
                        e.Copied = from + slice;
                    }
                    if (e.Copied < frames) break;
                    e.Ready = true;
                    e.Rendered = null;
                    Copying.RemoveAt(i);
                }
                WorstCopyMs = Mathf.Max(WorstCopyMs, (Time.realtimeSinceStartup - began) * 1000f);
            }
            if (Time.unscaledTime < _nextSweep) return;
            _nextSweep = Time.unscaledTime + 5f;
            Sweep();
        }

        private static void Sweep()
        {
            Old.Clear();
            foreach (KeyValuePair<string, Entry> kv in Entries)
            {
                Entry e = kv.Value;
                if (e.Clip == null) Old.Add(kv.Key);
                else if (e.Ready && OnlyForAWhile(e) && Time.unscaledTime - e.UsedAt > KeepSeconds) Old.Add(kv.Key);
            }
            Forget();
        }

        // Gives up what stands in Old.
        private static void Forget()
        {
            foreach (string name in Old)
            {
                Entry e = Entries[name];
                Megabytes -= Size(e);
                if (e.Clip != null) UnityEngine.Object.Destroy(e.Clip);
                Entries.Remove(name);
            }
        }

        /// <summary>Says that a sound is still in use, so it is not given back.</summary>
        public static void Touch(string name)
        {
            if (Entries.TryGetValue(name, out Entry e)) e.UsedAt = Time.unscaledTime;
        }
    }
}
