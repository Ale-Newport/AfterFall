using System.Collections.Concurrent;
using System.Threading.Tasks;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The synthesised voices and noises of the uncommon infected, computed on a worker thread while the world loads.</summary>
    internal static class KindSounds
    {
        private static readonly string[] Names = { "infected_inhale", "infected_scream", "body_hiss", "body_burst", "cough0", "cough1" };
        private static readonly ConcurrentDictionary<string, float[]> Ready = new ConcurrentDictionary<string, float[]>();
        private static bool _started;

        /// <summary>Starts computing every sound in the background (once).</summary>
        public static void Prepare()
        {
            if (_started) return;
            _started = true;
            Task.Run(() =>
            {
                foreach (string name in Names) Ready[name] = Samples(name);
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
            switch (name)
            {
                case "infected_inhale": return Render(1.5f, Inhale);
                case "infected_scream": return Render(1.9f, Scream);
                case "body_hiss": return Render(1.9f, Hiss);
                case "body_burst": return Render(1.1f, Burst);
                case "cough0": return Render(0.75f, (t, s) => Cough(t, s, 1f));
                case "cough1": return Render(0.75f, (t, s) => Cough(t, s, 0.88f));
                default: return null;
            }
        }

        private delegate float Sample(float t, State s);

        /// <summary>The noise source and the filters of one clip.</summary>
        private sealed class State
        {
            private uint _seed = 2463534242u;
            private readonly float[] _low = new float[4], _band = new float[4];

            public float Noise()
            {
                _seed ^= _seed << 13;
                _seed ^= _seed >> 17;
                _seed ^= _seed << 5;
                return (_seed & 0xFFFFFF) / (float)0x800000 - 1f;
            }

            /// <summary>A resonant band-pass around <paramref name="hz"/>; <paramref name="damp"/> 0.1 (ringing) to 1.</summary>
            public float Band(int slot, float x, float hz, float damp)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(hz, ProceduralAudio.Rate * 0.16f) / ProceduralAudio.Rate);
                _low[slot] += f * _band[slot];
                _band[slot] += f * (x - _low[slot] - damp * _band[slot]);
                return _band[slot] * damp;
            }

            public float Low(int slot, float x, float hz)
            {
                Band(slot, x, hz, 1.2f);
                return _low[slot];
            }
        }

        private static float[] Render(float seconds, Sample sample)
        {
            int n = (int)(seconds * ProceduralAudio.Rate);
            var data = new float[n];
            var s = new State();
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)ProceduralAudio.Rate;
                data[i] = Mathf.Clamp(sample(t, s), -1f, 1f) * Mathf.Clamp01((seconds - t) / 0.03f);
            }
            return data;
        }

        /// <summary>A long rattling breath in, rising towards the scream.</summary>
        private static float Inhale(float t, State s)
        {
            float k = t / 1.5f, hz = Mathf.Lerp(420f, 1500f, k * k), rattle = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * (19f + 13f * k) * t);
            return (s.Band(0, s.Noise(), hz, 0.32f) * 2.6f * rattle + s.Band(1, s.Noise(), hz * 2.3f, 0.4f) * 0.9f) * Mathf.Clamp01(t / 0.25f) * (0.35f + 0.65f * k) * Mathf.Clamp01((1.48f - t) / 0.05f);
        }

        /// <summary>A torn, shrill voice through two formants: it climbs, breaks and falls.</summary>
        private static float Scream(float t, State s)
        {
            // The phase is the integral of the pitch: 700 Hz, up by 520 within 0.2 s, down at the end.
            float up = t < 0.2f ? t * t / 0.4f : t - 0.1f, down = Mathf.Max(0f, t - 1.15f);
            float phase = 700f * t + 520f * up - 500f * down * down + 1.5f * Mathf.Sin(2f * Mathf.PI * 8.3f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * 57f * t);
            float saw = 2f * Mathf.Repeat(phase, 1f) - 1f, half = 2f * Mathf.Repeat(phase * 0.5f, 1f) - 1f;
            float voice = saw * 0.7f + half * 0.45f * Mathf.Clamp01((t - 0.55f) / 0.4f) + s.Noise() * (0.28f + 0.25f * Mathf.Clamp01(down * 2f));
            float mouth = s.Band(0, voice, 1250f, 0.35f) * 1.5f + s.Band(1, voice, 2900f, 0.3f) * 1.25f + voice * 0.12f;
            return (float)System.Math.Tanh(mouth * 1.5f) * 0.92f * Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((1.85f - t) / 0.55f);
        }

        /// <summary>Gas under pressure, rising, with wet creaks of skin.</summary>
        private static float Hiss(float t, State s)
        {
            float k = t / 1.9f, creak = Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * (3f + 5f * k) * t)), groan = Mathf.Sin(2f * Mathf.PI * (74f + 46f * k * k) * t + 2f * Mathf.Sin(2f * Mathf.PI * 11f * t));
            return (s.Band(0, s.Noise(), Mathf.Lerp(1900f, 4200f, k), 0.6f) * (0.25f + 0.75f * k) + groan * creak * creak * 0.34f * (0.3f + 0.7f * k)) * Mathf.Clamp01(t / 0.12f);
        }

        /// <summary>A dull wet clap, then drops and gas.</summary>
        private static float Burst(float t, State s)
        {
            float thump = Mathf.Sin(2f * Mathf.PI * (46f * t + 3.2f * (1f - Mathf.Exp(-t * 22f)))) * Mathf.Exp(-t * 15f) * 1.1f;
            float wet = s.Low(0, s.Noise(), 1100f) * Mathf.Exp(-t * 17f) * 2.4f, spatter = s.Noise() > 0.988f ? 1f : 0f;
            return (float)System.Math.Tanh(thump + wet + s.Band(1, spatter, 900f, 0.2f) * 7f * Mathf.Exp(-t * 5f) + s.Band(2, s.Noise(), 2600f, 0.8f) * 0.32f * Mathf.Exp(-t * 3.2f));
        }

        /// <summary>Two coughs: a burst of air from the chest, then the voice after it.</summary>
        private static float Cough(float t, State s, float pitch)
        {
            float u = t < 0.36f ? t : t - 0.36f, loud = t < 0.36f ? 1f : 0.8f, air = Mathf.Clamp01(u / 0.008f) * Mathf.Exp(-u * 15f);
            float voice = 2f * Mathf.Repeat((165f * pitch - 60f * u) * u, 1f) - 1f;
            return (float)System.Math.Tanh((s.Band(0, s.Noise(), 1150f * pitch, 0.5f) * 2.6f + s.Band(1, s.Noise(), 520f * pitch, 0.5f) * 2f + s.Band(2, voice, 640f * pitch, 0.5f) * 0.9f) * air * 1.4f) * loud * 0.8f;
        }
    }
}
