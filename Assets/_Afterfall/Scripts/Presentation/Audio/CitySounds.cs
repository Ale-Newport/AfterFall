using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The sounds of a city that fails: the mains dropping out, a tap, a helicopter, sirens, a church bell, shots a long way
    /// off and a transformer going up. Computed on a worker thread while the world loads, like <see cref="CombatSounds"/>.
    /// </summary>
    internal static class CitySounds
    {
        private static readonly string[] Names = { "mains_off", "mains_on", "tap", "loop_rotor", "loop_siren", "loop_blaze", "church_bell", "far_shots0", "far_shots1", "transformer", "far_boom" };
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
            var s = new CombatSounds.Synth(name, 0);
            switch (name)
            {
                // A relay drops, and the hum of every lamp and fridge in the street winds down after it.
                case "mains_off": return s.Render(1.8f, t => Soft(s.Low(0, s.Noise(), 700f) * Decay(t, .001f, .05f) * 2.2f + Tone(72f, t) * Decay(t, .002f, .09f)
                    + Glide(t, 100f, 32f, .8f) * Decay(t - .03f, .02f, .55f) * .4f + Glide(t, 200f, 64f, .8f) * Decay(t - .03f, .02f, .4f) * .16f));
                case "mains_on": return s.Render(1.5f, t => Soft(s.Low(0, s.Noise(), 900f) * Decay(t, .001f, .04f) * 2f + Tone(85f, t) * Decay(t, .002f, .08f)
                    + (Tone(100f, t) * .32f + Tone(200f, t) * .12f) * Mathf.Clamp01(t / .35f) * Mathf.Clamp01((1.5f - t) / .9f)));
                // Water into a basin: a hiss with bubbles of changing pitch in it.
                case "tap": return s.Render(1.7f, t => (s.Band(0, s.Noise(), 1700f + 500f * Mathf.Sin(9f * t), .5f) * .22f + s.Band(1, s.Noise(), 520f + 160f * Mathf.Sin(23f * t + 2f * Mathf.Sin(7f * t)), .16f) * .16f)
                    * Mathf.Clamp01(t / .08f) * Mathf.Clamp01((1.7f - t) / .5f));
                // Eleven blades a second: each a dull slap with air behind it, over the whine of the turbine.
                case "loop_rotor": return Loop(2f, t =>
                {
                    float beat = Mathf.Repeat(t * 11f, 1f), slap = Mathf.Exp(-beat * 7f);
                    return Soft(s.Low(0, s.Noise(), 240f) * slap * 3.6f + Tone(66f, t) * slap * .55f + s.Band(1, s.Noise(), 900f, .7f) * (.05f + .1f * slap)
                        + (Tone(1210f, t) + Tone(1815f, t) * .5f) * .018f);
                });
                // Two tones that change every half second; whole cycles, so it loops.
                case "loop_siren": return Loop(2f, t =>
                {
                    float hz = Mathf.Repeat(t, 1f) < .5f ? 440f : 586f;
                    return s.Low(0, Mathf.Sign(Tone(hz, t)) * .5f + Tone(hz * 2f, t) * .3f, 2600f) * .55f;
                });
                case "loop_blaze": return Loop(3f, t => Soft(s.Low(0, s.Noise(), 160f) * 2.6f * (.8f + .2f * Mathf.Sin(2f * Mathf.PI * t / 1.5f)) + s.Low(1, s.Noise(), 900f) * .35f
                    + s.Crackle(t % 1f, 14f, 60f) * .7f));
                // A bronze bell: hum, prime, tierce, quint and nominal, each dying at its own pace.
                case "church_bell": return s.Render(4.2f, t => Soft((Tone(131f, t) * Decay(t, .004f, 2.4f) * .5f + Tone(262f, t) * Decay(t, .003f, 1.5f) * .5f + Tone(312f, t) * Decay(t, .003f, 1.2f) * .42f
                    + Tone(393f, t) * Decay(t, .002f, .8f) * .26f + Tone(524f, t) * Decay(t, .002f, 1f) * .36f + Tone(1048f, t) * Decay(t, .001f, .35f) * .14f
                    + s.Band(0, s.Noise(), 2400f, .4f) * Decay(t, .0006f, .02f) * .5f) * .85f));
                // Heard across half a district: no crack left, only dull knocks and their echo.
                case "far_shots0": return Shots(s, new[] { 0f, .19f, .4f, .58f, 1.15f }, 2.6f);
                case "far_shots1": return Shots(s, new[] { 0f, .11f, .22f, .33f, .44f, .9f, 1.01f, 1.12f }, 2.6f);
                // The arc's buzz, the bang, and oil burning off.
                case "transformer": return s.Render(2.4f, t => Soft(Mathf.Sign(Tone(100f, t)) * s.Noise() * .55f * Step(t, 0f, .34f) + s.High(0, s.Noise(), 1400f) * Decay(t - .34f, .0005f, .03f) * 1.6f
                    + Glide(t - .34f, 120f, 34f, .12f) * Decay(t - .34f, .001f, .35f) * 1.5f + s.Low(1, s.Noise(), 420f) * Decay(t - .34f, .004f, .55f) * 2.4f + s.Crackle(t - .5f, 60f, .7f) * .6f));
                case "far_boom": return s.Render(3f, t => Soft(Glide(t, 62f, 30f, .3f) * Decay(t, .02f, .6f) * 1.1f + s.Low(0, s.Noise(), 130f) * Decay(t, .05f, .9f) * 4f));
                default: return null;
            }
        }

        private static float[] Shots(CombatSounds.Synth s, float[] at, float seconds) => s.Render(seconds, t =>
        {
            float knock = 0f, roll = 0f;
            foreach (float a in at)
            {
                knock += Decay(t - a, .003f, .035f);
                roll += Decay(t - a - .06f, .05f, .3f);
            }
            return Soft(s.Low(0, s.Noise(), 420f) * knock * 3.2f + s.Low(1, s.Noise(), 170f) * roll * 2.6f);
        });

        // A loop whose end runs into its beginning.
        private static float[] Loop(float seconds, Func<float, float> sample)
        {
            int n = (int)(seconds * ProceduralAudio.Rate), fade = n / 12;
            var raw = new float[n + fade];
            for (int i = 0; i < raw.Length; i++) raw[i] = Mathf.Clamp(sample(i / (float)ProceduralAudio.Rate), -1f, 1f);
            var data = new float[n];
            Array.Copy(raw, data, n);
            for (int i = 0; i < fade; i++) data[i] = Mathf.Lerp(raw[n + i], raw[i], i / (float)fade);
            return data;
        }

        private static float Tone(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);

        /// <summary>A tone sliding from one pitch to another, most of the way within <paramref name="seconds"/>.</summary>
        private static float Glide(float t, float from, float to, float seconds) =>
            t <= 0f ? 0f : Mathf.Sin(2f * Mathf.PI * (to * t + (from - to) * seconds * (1f - Mathf.Exp(-t / seconds))));

        private static float Decay(float t, float attack, float decay) => t < 0f ? 0f : t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);

        private static float Step(float t, float from, float to) => t >= from && t < to ? 1f : 0f;

        private static float Soft(float x) => (float)Math.Tanh(x);
    }
}
