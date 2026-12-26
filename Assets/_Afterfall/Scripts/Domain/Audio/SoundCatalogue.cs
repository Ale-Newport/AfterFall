using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Audio
{
    /// <summary>
    /// Every sound of the game by name. The areas of the catalogue live in their own files; a sound with several versions is
    /// found under its plain name and as "name0", "name1" and so on.
    /// </summary>
    public static partial class SoundCatalogue
    {
        private static readonly object Gate = new object();
        private static Dictionary<string, SoundRecipe> _byName;
        private static List<SoundRecipe> _all;

        public static IReadOnlyList<SoundRecipe> All
        {
            get
            {
                Build();
                return _all;
            }
        }

        /// <summary>The recipe of a clip name ("groan2", or what <see cref="SpeechClip"/> gives) or null.</summary>
        public static SoundRecipe Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (name.StartsWith(SpeechPrefix, StringComparison.Ordinal)) return SpeechRecipe(name);
            Build();
            return _byName.TryGetValue(name, out SoundRecipe r) ? r : null;
        }

        /// <summary>Whether a clip is heard at all this far from where it sounds: a caption tells of nothing further away.</summary>
        public static bool Carries(string name, float metres) => Find(name) is SoundRecipe r && metres < r.Reach;

        /// <summary>The names of every version of a recipe.</summary>
        public static IEnumerable<string> Names(SoundRecipe r)
        {
            if (r.Takes == 1) yield return r.Name;
            else
                for (int i = 0; i < r.Takes; i++) yield return r.Name + i;
        }

        private static void Build()
        {
            if (_byName != null) return;
            lock (Gate)
            {
                if (_byName != null) return;
                var all = new List<SoundRecipe>();
                AddImpacts(all);
                AddCombat(all);
                AddDoorsAndTools(all);
                AddDevices(all);
                AddSteps(all);
                AddInfected(all);
                AddPeople(all);
                AddWeather(all);
                AddAmbience(all);
                AddDistant(all);
                AddEngines(all);
                AddRoad(all);
                AddTransit(all);
                AddWindows(all);
                AddKinds(all);
                AddCity(all);
                AddMusic(all);
                AddSignals(all);
                var map = new Dictionary<string, SoundRecipe>(StringComparer.Ordinal);
                foreach (SoundRecipe r in all)
                {
                    map.Add(r.Name, r);
                    if (r.Takes > 1)
                        for (int i = 0; i < r.Takes; i++) map.Add(r.Name + i, r);
                }
                // The name it had before there was a bed for every kind of land.
                map.Add("loop_night", map["bed_night"]);
                _all = all;
                _byName = map;
            }
        }

        // ------------------------------------------------------------------ making recipes

        /// <summary>A mono sound built on one <see cref="SynthVoice"/>. The action gets the version's number.</summary>
        private static SoundRecipe One(List<SoundRecipe> all, string name, SoundBus bus, float seconds, float loudness, Action<SynthVoice, int> make, SoundShape shape = default,
            int takes = 1, int priority = 40, float reach = 40f, bool loop = false, int rate = 44100, bool onDemand = false)
        {
            var r = new SoundRecipe(name, bus, seconds, loudness, (self, clip) =>
            {
                var v = new SynthVoice(self.Rate, self.Seconds, clip, self.Loop);
                make(v, self.Takes == 1 ? 0 : Math.Max(0, clip[clip.Length - 1] - '0'));
                return new SoundBuffer(v.Samples, self.Rate);
            })
            {
                Takes = takes, Priority = priority, Reach = reach, Loop = loop, Rate = rate, Shape = shape, OnDemand = onDemand
            };
            all.Add(r);
            return r;
        }

        /// <summary>Adds one event to a stereo sound: when, how long, where between the speakers (-1..1), and what it is.</summary>
        private delegate void PlaceEvent(float at, float seconds, float pan, Action<SynthVoice> make);

        /// <summary>A looping stereo sound: the two sides are computed with different chances, then <paramref name="events"/> are put between them.</summary>
        private static SoundRecipe Wide(List<SoundRecipe> all, string name, SoundBus bus, float seconds, float loudness, Action<SynthVoice> side, Action<SynthVoice, PlaceEvent> events,
            SoundShape shape = default, int rate = 22050)
        {
            var r = new SoundRecipe(name, bus, seconds, loudness, (self, clip) =>
            {
                var left = new SynthVoice(self.Rate, self.Seconds, clip + ":l", true);
                var right = new SynthVoice(self.Rate, self.Seconds, clip + ":r", true);
                side(left);
                side(right);
                int n = left.Samples.Length;
                var x = new float[n * 2];
                for (int i = 0; i < n; i++)
                {
                    x[i * 2] = left.Samples[i];
                    x[i * 2 + 1] = right.Samples[i];
                }
                int count = 0;
                events?.Invoke(new SynthVoice(self.Rate, 0.01f, clip + ":places"), (at, length, pan, make) =>
                {
                    var e = new SynthVoice(self.Rate, length, clip + ":event" + count++);
                    make(e);
                    float l = (float)Math.Cos((pan + 1f) * Math.PI / 4.0), g = (float)Math.Sin((pan + 1f) * Math.PI / 4.0);
                    int from = (int)(at * self.Rate);
                    // What rings on past the end is heard at the beginning.
                    for (int i = 0; i < e.Samples.Length; i++)
                    {
                        int k = (from + i) % n;
                        x[k * 2] += e.Samples[i] * l;
                        x[k * 2 + 1] += e.Samples[i] * g;
                    }
                });
                return new SoundBuffer(x, self.Rate, 2);
            })
            {
                Loop = true, Channels = 2, Rate = rate, Shape = shape, OnDemand = true, Priority = 100, Reach = 0f
            };
            all.Add(r);
            return r;
        }
    }
}
