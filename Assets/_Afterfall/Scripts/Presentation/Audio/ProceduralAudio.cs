using System;
using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Synthesises every sound effect at startup (noise bursts, decaying tones, engine loops),
    /// so the game ships without third-party audio. Clips are cached by name.
    /// </summary>
    public static class ProceduralAudio
    {
        public const int Rate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip Get(string name)
        {
            if (Cache.TryGetValue(name, out AudioClip c) && c != null) return c;
            c = Build(name);
            Cache[name] = c;
            return c;
        }

        private static AudioClip Build(string name)
        {
            var rnd = new System.Random(name.GetHashCode());
            switch (name)
            {
                case "step0": case "step1": case "step2": return Clip(name, 0.13f, (t, i) => Lowpass(Noise(rnd), 0.35f, i) * Env(t, 0.004f, 0.11f) * 0.55f);
                case "impact_wood": return Clip(name, 0.32f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 110 * t) * 0.7f + Noise(rnd) * 0.35f * Env(t, 0.001f, 0.03f)) * Env(t, 0.002f, 0.28f));
                case "impact_stone": return Clip(name, 0.25f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 1250 * t) * 0.25f * Env(t, 0.001f, 0.12f) + Noise(rnd) * 0.6f * Env(t, 0.001f, 0.06f)) * 0.8f);
                case "impact_metal": return Clip(name, 0.45f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 820 * t) * 0.35f + Mathf.Sin(2 * Mathf.PI * 1310 * t) * 0.2f) * Env(t, 0.001f, 0.4f) + Noise(rnd) * 0.3f * Env(t, 0.001f, 0.04f));
                case "impact_soft": return Clip(name, 0.18f, (t, i) => Lowpass(Noise(rnd), 0.2f, i) * Env(t, 0.003f, 0.15f) * 0.6f);
                case "swing": return Clip(name, 0.28f, (t, i) => Bandpass(Noise(rnd), i) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.28f)) * 0.5f);
                case "hit_flesh": return Clip(name, 0.22f, (t, i) => (Lowpass(Noise(rnd), 0.12f, i) * 1.2f + Mathf.Sin(2 * Mathf.PI * 70 * t) * 0.5f) * Env(t, 0.002f, 0.18f));
                case "player_hurt": return Clip(name, 0.35f, (t, i) => (Saw(160 - 60 * t, t) * 0.25f + Noise(rnd) * 0.1f) * Env(t, 0.01f, 0.3f));
                case "groan0": case "groan1": case "groan2": return Groan(name, rnd, 1.1f + (float)rnd.NextDouble() * 0.6f);
                case "zombie_attack": return Clip(name, 0.5f, (t, i) => (Saw(180 + 220 * t, t) * 0.35f + Noise(rnd) * 0.25f) * Env(t, 0.02f, 0.45f));
                case "zombie_death": return Groan(name, rnd, 1.6f, 0.6f);
                case "build": return Clip(name, 0.16f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 300 * t) * 0.5f + Noise(rnd) * 0.4f * Env(t, 0.001f, 0.02f)) * Env(t, 0.001f, 0.14f));
                case "complete": return Clip(name, 0.6f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 523 * t) * Step(t, 0f, 0.3f) + Mathf.Sin(2 * Mathf.PI * 784 * t) * Step(t, 0.15f, 0.6f)) * 0.25f * Env(t, 0.01f, 0.55f));
                case "pickup": return Clip(name, 0.12f, (t, i) => Mathf.Sin(2 * Mathf.PI * (600 + 900 * t) * t) * 0.3f * Env(t, 0.005f, 0.1f));
                // Something learnt: three soft, rising notes.
                case "level_up": return Clip(name, 0.9f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 440 * t) * Step(t, 0f, 0.9f) * Env(t, 0.01f, 0.3f)
                    + Mathf.Sin(2 * Mathf.PI * 554 * t) * Step(t, 0.12f, 0.9f) * Env(t - 0.12f, 0.01f, 0.35f)
                    + Mathf.Sin(2 * Mathf.PI * 659 * t) * Step(t, 0.24f, 0.9f) * Env(t - 0.24f, 0.01f, 0.6f)) * 0.2f);
                // A car door: the latch's click, then the thud of the panel against the seal.
                case "door": return Clip(name, 0.38f, (t, i) => Mathf.Sin(2 * Mathf.PI * 2100 * t) * 0.2f * Env(t, 0.001f, 0.02f) + (Lowpass(Noise(rnd), 0.14f, i) * 1.1f + Mathf.Sin(2 * Mathf.PI * 85 * t) * 0.5f) * Step(t, 0.05f, 0.38f) * Env(t - 0.05f, 0.003f, 0.25f));
                // A pane knocked out: the crack, then the pieces ringing down.
                case "glass_break": return Clip(name, 0.95f, (t, i) => Noise(rnd) * 0.75f * Env(t, 0.0008f, 0.045f) + Shards(t, 26, 0.6f) * 0.5f
                    + (Noise(rnd) - Lowpass(Noise(rnd), 0.4f, i)) * 0.12f * Env(t, 0.01f, 0.3f));
                // Splinters dropping out of the frame.
                case "glass_clear": return Clip(name, 0.6f, (t, i) => Shards(t, 9, 0.42f) * 0.45f);
                // Knuckles on a pane that holds: a dull, short ring.
                case "glass_tap": return Clip(name, 0.3f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 410 * t) * 0.35f + Mathf.Sin(2 * Mathf.PI * 1130 * t) * 0.12f + Lowpass(Noise(rnd), 0.2f, i) * 0.5f * Env(t, 0.001f, 0.03f)) * Env(t, 0.001f, 0.22f));
                // A casement on its hinges: the catch, then wood on wood.
                case "window": return Clip(name, 0.5f, (t, i) => Mathf.Sin(2 * Mathf.PI * 1700 * t) * 0.16f * Env(t, 0.001f, 0.025f) + Lowpass(Noise(rnd), 0.28f, i) * 0.45f * Step(t, 0.05f, 0.42f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.05f) / 0.37f))
                    + Mathf.Sin(2 * Mathf.PI * 130 * t) * 0.3f * Step(t, 0.36f, 0.5f) * Env(t - 0.36f, 0.002f, 0.1f));
                // Rings running along a rail.
                case "curtain": return Clip(name, 0.55f, (t, i) => (Noise(rnd) - Lowpass(Noise(rnd), 0.35f, i)) * 0.2f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.5f)) * (0.55f + 0.45f * Mathf.Sin(2 * Mathf.PI * 21f * t)));
                // A hand pump's crank: a ratchet of ticks over the gurgle of fuel.
                case "pump": return Clip(name, 0.9f, (t, i) => (Mathf.Repeat(t * 9f, 1f) < 0.08f ? Noise(rnd) * 0.35f : 0f) + Lowpass(Noise(rnd), 0.05f, i) * 0.5f * Env(t, 0.05f, 0.8f));
                case "click": return Clip(name, 0.04f, (t, i) => Mathf.Sin(2 * Mathf.PI * 1800 * t) * 0.25f * Env(t, 0.001f, 0.035f));
                // A shot: a sharp crack, a low thump, and the boom rolling away.
                case "gunshot": return Clip(name, 1.2f, (t, i) => Noise(rnd) * 0.95f * Env(t, 0.0005f, 0.025f) + Mathf.Sin(2 * Mathf.PI * 62 * t) * 0.55f * Env(t, 0.001f, 0.09f)
                    + Lowpass(Noise(rnd), 0.05f, i) * 3.2f * Env(t, 0.004f, 0.45f));
                // A magazine seated or a cylinder closed: two metal clicks.
                case "reload": return Clip(name, 0.42f, (t, i) => (Step(t, 0f, 0.035f) + Step(t, 0.27f, 0.31f)) * (Mathf.Sin(2 * Mathf.PI * 2300 * t) * 0.3f + Noise(rnd) * 0.35f)
                    + Lowpass(Noise(rnd), 0.2f, i) * 0.2f * Step(t, 0.05f, 0.25f));
                // A match struck: the scrape, then the flare.
                case "match_strike": return Clip(name, 0.6f, (t, i) => Bandpass(Noise(rnd), i) * 0.8f * Env(t, 0.01f, 0.1f)
                    + Lowpass(Noise(rnd), 0.3f, i) * 0.45f * Step(t, 0.09f, 0.6f) * Env(t - 0.09f, 0.02f, 0.35f));
                // A burglar alarm: two harsh tones turning about four times a second, whole cycles so it loops.
                case "loop_alarm": return Loop(name, 1f, (t, i) => (Mathf.Sign(Mathf.Sin(2 * Mathf.PI * (Mathf.Repeat(t * 4f, 1f) < 0.5f ? 1480f : 1120f) * t)) * 0.22f
                    + Mathf.Sin(2 * Mathf.PI * 2600f * t) * 0.1f) * 0.8f);
                case "alert": return Clip(name, 0.5f, (t, i) => Mathf.Sin(2 * Mathf.PI * (t < 0.25f ? 660 : 440) * t) * 0.3f * Env(t, 0.01f, 0.48f));
                case "warning": return Clip(name, 1.6f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 55 * t) + Mathf.Sin(2 * Mathf.PI * 82 * t) * 0.6f) * 0.3f * Mathf.Sin(Mathf.PI * t / 1.6f));
                case "loop_generator": return Loop(name, 1f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 50 * t) * 0.4f + Saw(100, t) * 0.15f + Lowpass(Noise(rnd), 0.1f, i) * 0.2f) * (0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 12 * t)));
                case "loop_workshop": return Loop(name, 2f, (t, i) => Mathf.Sin(2 * Mathf.PI * 180 * t) * 0.18f + Saw(90, t) * 0.06f + (Mathf.Repeat(t, 1f) < 0.05f ? Noise(rnd) * 0.4f : 0f));
                case "loop_fire": return Loop(name, 2f, (t, i) => Lowpass(Noise(rnd), 0.25f, i) * 0.25f + (rnd.NextDouble() < 0.0006 ? 0.8f : 0f));
                case "loop_rain": return Loop(name, 4f, (t, i) =>
                {
                    // Hiss (noise minus its low end) with the odd louder drop.
                    float n = Noise(rnd);
                    return (n - Lowpass(n, 0.08f, i)) * 0.4f + (rnd.NextDouble() < 0.0015 ? Noise(rnd) * 0.45f : 0f);
                });
                case "thunder": return Clip(name, 5f, (t, i) => Lowpass(Noise(rnd), 0.018f + 0.03f * Env(t, 0.01f, 0.4f), i) * 7f * Env(t, 0.12f, 3.6f) * (0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 1.1f * t)));
                case "thunder_crack": return Clip(name, 4f, (t, i) => Noise(rnd) * 0.85f * Env(t, 0.001f, 0.07f) + Lowpass(Noise(rnd), 0.035f, i) * 6f * Env(t, 0.02f, 2.8f));
                // A four-stroke engine at idle (the source's pitch raises it with revs): firing pulses, their
                // harmonics and exhaust rumble; whole cycles in one second so it loops seamlessly.
                case "loop_engine": return Loop(name, 1f, (t, i) =>
                {
                    float fire = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2 * Mathf.PI * 30f * t)), 6f);
                    return Saw(30f, t) * 0.18f + Mathf.Sin(2 * Mathf.PI * 60f * t) * 0.2f + Mathf.Sin(2 * Mathf.PI * 90f * t) * 0.08f
                        + fire * 0.35f + Lowpass(Noise(rnd), 0.12f, i) * 0.18f;
                });
                case "engine_start": return Clip(name, 1.1f, (t, i) =>
                {
                    // The starter cranks, then the engine catches.
                    float crank = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2 * Mathf.PI * 9f * t)), 4f) * Step(t, 0f, 0.6f);
                    float run = (Saw(30f, t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 60f * t) * 0.25f) * Mathf.Clamp01((t - 0.55f) * 4f);
                    return (crank * 0.5f + Lowpass(Noise(rnd), 0.2f, i) * 0.2f * Step(t, 0f, 0.6f) + run) * Env(t, 0.01f, 1.2f);
                });
                // Someone in terror: the pitch leaps up, holds with a tremor and breaks as the breath runs out.
                case "scream": return Clip(name, 1.5f, (t, i) =>
                {
                    float rise = Mathf.Clamp01(t / 0.12f), fall = Mathf.Clamp01((t - 0.9f) / 0.6f);
                    // The whole phase is integrated from the pitch curve, or the tremor would smear into noise.
                    float phase = 620f * t + 330f * (t < 0.12f ? t * rise * 0.5f : t - 0.06f) - 420f * fall * fall * 0.3f + 1.6f * Mathf.Sin(2 * Mathf.PI * 7f * t);
                    float voice = 2f * Mathf.Repeat(phase, 1f) - 1f;
                    float breath = Noise(rnd) * (0.12f + 0.35f * fall);
                    return (Lowpass(voice, 0.32f, i) * 0.55f + Mathf.Sin(2 * Mathf.PI * 2f * phase) * 0.16f + breath) * Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((1.5f - t) / 0.5f) * 0.8f;
                });
                case "radio_static": return Clip(name, 1.6f, (t, i) =>
                    Lowpass(Noise(rnd), 0.45f, i) * (0.35f + 0.25f * Mathf.Sin(2 * Mathf.PI * 1.3f * t)) * Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((1.6f - t) / 0.4f));
                // Someone reading the news on a small speaker: syllables, no words.
                case "radio_voice": return Clip(name, 2.6f, (t, i) =>
                {
                    float syllable = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2 * Mathf.PI * 2.4f * t + 1.7f * Mathf.Sin(2 * Mathf.PI * 0.7f * t))), 0.6f);
                    float phase = 128f * t + 2.2f * Mathf.Sin(2 * Mathf.PI * 1.1f * t);
                    float voice = (2f * Mathf.Repeat(phase, 1f) - 1f) * 0.4f + Mathf.Sin(2 * Mathf.PI * 5f * phase) * 0.18f + Mathf.Sin(2 * Mathf.PI * 9f * phase) * 0.1f;
                    float hiss = Lowpass(Noise(rnd), 0.5f, i) * 0.12f;
                    return (Mathf.Clamp(voice * syllable * 1.8f, -0.5f, 0.5f) + hiss) * Mathf.Clamp01(t / 0.06f) * Mathf.Clamp01((2.6f - t) / 0.3f);
                });
                // A dozen voices shouting over each other, some way off.
                case "crowd_panic":
                {
                    const int voices = 9;
                    var start = new float[voices];
                    var pitch = new float[voices];
                    var length = new float[voices];
                    for (int v = 0; v < voices; v++)
                    {
                        start[v] = (float)rnd.NextDouble() * 2.2f;
                        pitch[v] = 190f + (float)rnd.NextDouble() * 420f;
                        length[v] = 0.45f + (float)rnd.NextDouble() * 0.7f;
                    }
                    return Clip(name, 3.2f, (t, i) =>
                    {
                        float sum = 0f;
                        for (int v = 0; v < voices; v++)
                        {
                            float u = t - start[v];
                            if (u < 0f || u > length[v]) continue;
                            float phase = pitch[v] * (u + 0.12f * Mathf.Sin(Mathf.PI * u / length[v])) + 1.2f * Mathf.Sin(2 * Mathf.PI * 6f * u);
                            sum += (2f * Mathf.Repeat(phase, 1f) - 1f) * Mathf.Sin(Mathf.PI * u / length[v]);
                        }
                        // Feet and shoving under the voices.
                        return Lowpass(sum * 0.3f + Noise(rnd) * 0.16f, 0.22f, i) * 0.95f * Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((3.2f - t) / 0.6f);
                    });
                }
                // A car horn: two reeds a third apart.
                case "horn": return Clip(name, 0.75f, (t, i) => Lowpass(Saw(392f, t) * 0.5f + Saw(494f, t) * 0.42f, 0.42f, i) * Mathf.Clamp01(t / 0.015f) * Mathf.Clamp01((0.75f - t) / 0.06f) * 0.55f);
                case "loop_wind": return Loop(name, 6f, (t, i) => Lowpass(Noise(rnd), 0.03f, i) * 2.2f * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * t / 6f)));
                case "loop_night": return Loop(name, 3f, (t, i) => Mathf.Sin(2 * Mathf.PI * 4200 * t) * 0.05f * (Mathf.Repeat(t * 7f, 1f) < 0.12f && Mathf.Repeat(t, 1.5f) < 0.6f ? 1f : 0f) + Lowpass(Noise(rnd), 0.03f, i) * 0.8f);
                default: return CombatSounds.Build(name) ?? KindSounds.Build(name) ?? CitySounds.Build(name) ?? Clip(name, 0.1f, (t, i) => 0f);
            }
        }

        private static AudioClip Groan(string name, System.Random rnd, float length, float pitch = 1f)
        {
            float f0 = (85f + (float)rnd.NextDouble() * 40f) * pitch;
            return Clip(name, length, (t, i) =>
            {
                float vib = Mathf.Sin(2 * Mathf.PI * 5.5f * t) * 6f;
                float f = f0 + vib - 25f * t / length;
                float v = Saw(f, t) * 0.35f + Lowpass(Noise(rnd), 0.15f, i) * 0.25f;
                return v * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / length)) * 0.8f;
            });
        }

        // ------------------------------------------------------------------ synthesis helpers

        private static float _lp, _bpLow, _bpBand;

        private static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        private static float Lowpass(float x, float a, int i)
        {
            if (i == 0) _lp = 0f;
            _lp += a * (x - _lp);
            return _lp;
        }

        private static float Bandpass(float x, int i)
        {
            if (i == 0) _bpLow = _bpBand = 0f;
            _bpLow += 0.3f * _bpBand;
            float high = x - _bpLow - 0.5f * _bpBand;
            _bpBand += 0.3f * high;
            return _bpBand;
        }

        private static float Saw(float freq, float t) => 2f * Mathf.Repeat(freq * t, 1f) - 1f;

        /// <summary>Attack/decay envelope.</summary>
        private static float Env(float t, float attack, float decay) => t < attack ? t / attack : Mathf.Exp(-(t - attack) / Mathf.Max(0.001f, decay) * 4f);

        private static float Step(float t, float from, float to) => t >= from && t < to ? 1f : 0f;

        // So many pieces of glass landing one after the other over some seconds, each with its own short ring.
        private static float Shards(float t, int count, float over)
        {
            float sum = 0f;
            for (int k = 0; k < count; k++)
            {
                float at = over * Mathf.Pow((k + 0.4f * Mathf.Repeat(k * 0.618f, 1f)) / count, 1.4f), since = t - at;
                if (since < 0f || since > 0.16f) continue;
                sum += Mathf.Sin(2 * Mathf.PI * (2300f + 3900f * Mathf.Repeat(k * 0.382f + 0.13f, 1f)) * since) * Env(since, 0.0006f, 0.03f + 0.05f * Mathf.Repeat(k * 0.27f, 1f)) * (0.3f + 0.4f * Mathf.Repeat(k * 0.71f, 1f));
            }
            return sum;
        }

        private static AudioClip Clip(string name, float seconds, Func<float, int, float> sample)
        {
            int n = Mathf.Max(1, (int)(seconds * Rate));
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate, i), -1f, 1f);
            AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Loopable clip: the last 10% is cross-faded into the start to avoid clicks.</summary>
        private static AudioClip Loop(string name, float seconds, Func<float, int, float> sample)
        {
            int n = (int)(seconds * Rate);
            int fade = n / 10;
            var raw = new float[n + fade];
            for (int i = 0; i < raw.Length; i++) raw[i] = sample(i / (float)Rate, i);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = raw[i];
                if (i < fade)
                {
                    float k = i / (float)fade;
                    v = raw[i] * k + raw[n + i] * (1f - k);
                }
                data[i] = Mathf.Clamp(v, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
