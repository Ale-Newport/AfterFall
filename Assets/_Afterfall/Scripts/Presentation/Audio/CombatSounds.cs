using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The sounds of fighting: swings, blows by what strikes and what is struck, four families of shots, explosions and a
    /// heartbeat. The samples are computed on a worker thread while the world loads (<see cref="Prepare"/>), so the first
    /// shot does not stall the picture; names ending in 0 and 1 are two takes of one sound.
    /// </summary>
    internal static class CombatSounds
    {
        private static readonly string[] Names =
        {
            "swing_light", "swing_heavy", "swing_blade", "hit_blunt0", "hit_blunt1", "hit_blade0", "hit_blade1", "hit_stab0", "hit_stab1", "hit_kill0", "hit_kill1",
            "hit_metal", "hit_wood", "hit_stone", "body_fall", "shove0", "shove1", "gunshot_pistol0", "gunshot_pistol1", "gunshot_magnum0", "gunshot_magnum1", "gunshot_shotgun0", "gunshot_shotgun1",
            "gunshot_rifle0", "gunshot_rifle1", "explosion", "explosion_far", "heartbeat", "casing"
        };

        private static readonly ConcurrentDictionary<string, float[]> Ready = new ConcurrentDictionary<string, float[]>();
        private static bool _started;

        /// <summary>Starts computing every sound in the background (once).</summary>
        public static void Prepare()
        {
            if (_started) return;
            _started = true;
            Task.Run(() =>
            {
                foreach (string name in Names)
                {
                    float[] samples = Samples(name);
                    if (samples != null) Ready[name] = samples;
                }
            });
        }

        /// <summary>The clip of <paramref name="name"/>, or null when it is not one of these.</summary>
        public static AudioClip Build(string name)
        {
            if (!Ready.TryRemove(name, out float[] samples)) samples = Samples(name);
            if (samples == null) return null;
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, ProceduralAudio.Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float[] Samples(string name)
        {
            char last = name[name.Length - 1];
            int take = last == '1' ? 1 : 0;
            string kind = last == '0' || last == '1' ? name.Substring(0, name.Length - 1) : name;
            var s = new Synth(kind, take);
            float bend = take == 0 ? 1f : 0.88f; // the second take is a little lower
            switch (kind)
            {
                case "swing_light": return s.Render(0.22f, t => s.Band(0, s.Noise(), Mathf.Lerp(700f, 1900f, t / 0.22f), 0.5f) * Bell(t, 0.22f) * 0.75f);
                case "swing_heavy": return s.Render(0.42f, t => (s.Band(0, s.Noise(), Mathf.Lerp(220f, 720f, t / 0.42f), 0.6f) * 1.3f + s.Low(1, s.Noise(), 160f) * 1.2f) * Bell(t, 0.42f) * 1.35f);
                case "swing_blade": return s.Render(0.26f, t => (s.Band(0, s.Noise(), Mathf.Lerp(2300f, 5200f, t / 0.26f), 0.35f) * 0.8f + Tone(3150f, t) * 0.03f) * Bell(t, 0.26f) * 0.66f);
                case "hit_blunt": return s.Render(0.28f, t => Soft((Sweep(t, 130f * bend, 48f, 0.07f) * Decay(t, 0.001f, 0.12f) * 1.1f
                    + s.Low(0, s.Noise(), 900f * bend) * Decay(t, 0.001f, 0.07f) * 1.6f + s.Band(1, s.Noise(), 340f * bend, 0.4f) * Decay(t, 0.001f, 0.03f)) * 1.1f));
                case "hit_blade": return s.Render(0.3f, t => Soft(s.High(0, s.Noise(), 2400f * bend) * Decay(t, 0.001f, 0.03f) * 0.8f
                    + s.Low(1, s.Noise(), 1300f * bend) * Decay(t - 0.012f, 0.004f, 0.11f) * 1.5f + Sweep(t, 100f, 55f, 0.05f) * Decay(t, 0.001f, 0.07f) * 0.7f));
                case "hit_stab": return s.Render(0.2f, t => Soft(s.Band(0, s.Noise(), 1500f * bend, 0.5f) * Decay(t, 0.001f, 0.02f) * 0.8f
                    + s.Low(1, s.Noise(), 650f * bend) * Decay(t - 0.008f, 0.003f, 0.08f) * 1.8f));
                case "hit_kill": return s.Render(0.55f, t => Soft(Sweep(t, 120f * bend, 38f, 0.09f) * Decay(t, 0.001f, 0.2f) * 1.3f + s.Low(0, s.Noise(), 750f * bend) * Decay(t, 0.001f, 0.12f) * 1.8f
                    + s.Crackle(t, 90f, 0.16f) * 0.9f + s.Low(1, s.Noise(), 1500f) * Decay(t - 0.05f, 0.01f, 0.2f) * 0.6f));
                case "hit_metal": return s.Render(0.7f, t => Soft((Tone(612f, t) * 0.4f + Tone(1437f, t) * 0.3f * Decay(t, 0f, 0.3f) + Tone(2281f, t) * 0.22f * Decay(t, 0f, 0.18f) + Tone(3533f, t) * 0.12f * Decay(t, 0f, 0.1f)) * Decay(t, 0.0005f, 0.5f)
                    + s.High(0, s.Noise(), 1800f) * Decay(t, 0.0005f, 0.012f)));
                case "hit_wood": return s.Render(0.3f, t => Soft((Sweep(t, 260f, 170f, 0.03f) * 0.8f + Tone(430f, t) * 0.35f * Decay(t, 0f, 0.04f)) * Decay(t, 0.0008f, 0.09f) + s.Low(0, s.Noise(), 2200f) * Decay(t, 0.0008f, 0.03f) * 1.1f));
                case "hit_stone": return s.Render(0.3f, t => Soft(s.Band(0, s.Noise(), 2100f, 0.5f) * Decay(t, 0.0006f, 0.04f) * 1.4f + Tone(980f, t) * 0.25f * Decay(t, 0.0006f, 0.05f) + s.Crackle(t, 60f, 0.2f) * 0.25f));
                case "body_fall": return s.Render(0.5f, t => Soft(Sweep(t, 90f, 42f, 0.06f) * Decay(t, 0.002f, 0.16f) + s.Low(0, s.Noise(), 420f) * Decay(t, 0.003f, 0.16f) * 2.2f
                    + s.Low(1, s.Noise(), 700f) * Decay(t - 0.14f, 0.004f, 0.1f) * 1.1f));
                case "shove": return s.Render(0.24f, t => Soft(s.Low(0, s.Noise(), 520f * bend) * Decay(t, 0.004f, 0.07f) * 2.4f + Sweep(t, 95f * bend, 60f, 0.05f) * Decay(t, 0.003f, 0.08f) * 0.7f));
                case "gunshot_pistol": return Shot(s, bend, 1f, 1.5f, 170f, 0.05f, 0.028f, 0.35f, 1500f);
                case "gunshot_magnum": return Shot(s, bend, 1.35f, 2.2f, 130f, 0.09f, 0.036f, 0.55f, 1100f);
                case "gunshot_shotgun": return Shot(s, bend, 1.5f, 2.3f, 100f, 0.13f, 0.05f, 0.6f, 800f);
                case "gunshot_rifle": return Shot(s, bend, 1.6f, 2.8f, 150f, 0.08f, 0.022f, 0.8f, 1300f);
                case "explosion": return s.Render(3.6f, t => Soft(s.Noise() * Decay(t, 0.0005f, 0.05f) * 1.6f + Sweep(t, 75f, 26f, 0.25f) * Decay(t, 0.002f, 0.7f) * 1.7f
                    + s.Low(0, s.Noise(), Mathf.Lerp(900f, 120f, Mathf.Clamp01(t / 0.9f))) * Decay(t, 0.004f, 1.3f) * 3.2f + s.Crackle(t - 0.25f, 26f, 1.4f) * 0.35f));
                case "explosion_far": return s.Render(3.4f, t => Soft(Sweep(t, 60f, 28f, 0.3f) * Decay(t, 0.02f, 0.8f) * 1.2f + s.Low(0, s.Noise(), Mathf.Lerp(260f, 80f, Mathf.Clamp01(t))) * Decay(t, 0.03f, 1.6f) * 4f));
                case "casing": return s.Render(0.35f, t => (Tone(4150f, t) * 0.5f + Tone(6230f, t) * 0.3f) * (Decay(t, 0.0005f, 0.035f) + Decay(t - 0.11f, 0.0005f, 0.03f) * 0.6f + Decay(t - 0.18f, 0.0005f, 0.02f) * 0.35f) * 0.7f);
                case "heartbeat": return s.Render(0.42f, t => (Sweep(t, 72f, 46f, 0.05f) * Decay(t, 0.012f, 0.09f) + Sweep(t - 0.17f, 62f, 40f, 0.05f) * Decay(t - 0.17f, 0.012f, 0.11f) * 0.8f) * 0.9f);
                default: return null;
            }
        }

        /// <summary>A shot: the crack at the muzzle, the thump behind it, and the open air giving it back.</summary>
        private static float[] Shot(Synth s, float bend, float seconds, float drive, float thump, float thumpDecay, float crackDecay, float tail, float tailHz) => s.Render(seconds, t =>
        {
            float crack = s.Noise() * Decay(t, 0.0004f, crackDecay) * 1.2f;
            float body = Sweep(t, thump * bend, 40f, 0.05f) * Decay(t, 0.001f, thumpDecay) * 1.1f;
            float roll = s.Low(0, s.Noise(), Mathf.Lerp(tailHz * bend, 180f, Mathf.Clamp01(t / tail))) * Decay(t, 0.006f, tail) * 1.1f;
            // Two echoes off whatever stands around.
            float echo = s.Low(1, s.Noise(), 900f) * (Decay(t - 0.14f, 0.01f, 0.08f) * 0.35f + Decay(t - 0.29f, 0.02f, 0.12f) * 0.22f);
            return Soft((crack + body + roll + echo) * drive) * 0.95f;
        });

        private static float Tone(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);

        /// <summary>A tone falling from one pitch to another, most of the way within <paramref name="seconds"/>.</summary>
        private static float Sweep(float t, float from, float to, float seconds) =>
            t <= 0f ? 0f : Mathf.Sin(2f * Mathf.PI * (to * t + (from - to) * seconds * (1f - Mathf.Exp(-t / seconds))));

        private static float Decay(float t, float attack, float decay) =>
            t < 0f ? 0f : t < attack ? t / Mathf.Max(1e-5f, attack) : Mathf.Exp(-(t - attack) / Mathf.Max(0.0005f, decay));

        private static float Bell(float t, float length)
        {
            float k = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / length));
            return k * k;
        }

        private static float Soft(float x) => (float)Math.Tanh(x);

        /// <summary>One sound being computed: its noise and its filters (so several can run at once).</summary>
        internal sealed class Synth
        {
            private readonly System.Random _random;
            private readonly float[] _low = new float[4], _band = new float[4];
            private float _crackle;

            public Synth(string name, int take)
            {
                int seed = 17 + take * 7919;
                foreach (char c in name) seed = unchecked(seed * 31 + c);
                _random = new System.Random(seed);
            }

            public float Noise() => (float)(_random.NextDouble() * 2.0 - 1.0);

            public float Low(int slot, float x, float hz)
            {
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * hz / ProceduralAudio.Rate);
                _low[slot] += a * (x - _low[slot]);
                return _low[slot];
            }

            public float High(int slot, float x, float hz) => x - Low(slot, x, hz);

            /// <summary>A resonant band around <paramref name="hz"/>; the smaller the damping, the clearer its pitch.</summary>
            public float Band(int slot, float x, float hz, float damping)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(hz, ProceduralAudio.Rate / 7f) / ProceduralAudio.Rate);
                _low[slot] += f * _band[slot];
                float high = x - _low[slot] - damping * _band[slot];
                _band[slot] += f * high;
                return _band[slot];
            }

            /// <summary>Small hard clicks, <paramref name="perSecond"/> on average, dying away.</summary>
            public float Crackle(float t, float perSecond, float decay)
            {
                if (t < 0f) return 0f;
                if (_random.NextDouble() < perSecond / ProceduralAudio.Rate) _crackle = 1f;
                _crackle *= 0.985f;
                return _crackle * Noise() * Mathf.Exp(-t / decay);
            }

            public float[] Render(float seconds, Func<float, float> sample)
            {
                int n = (int)(seconds * ProceduralAudio.Rate), fade = Mathf.Min(n / 8, 1200);
                var data = new float[n];
                for (int i = 0; i < n; i++)
                    data[i] = Mathf.Clamp(sample(i / (float)ProceduralAudio.Rate), -1f, 1f) * Mathf.Min(1f, (n - i) / (float)fade);
                return data;
            }
        }
    }
}
