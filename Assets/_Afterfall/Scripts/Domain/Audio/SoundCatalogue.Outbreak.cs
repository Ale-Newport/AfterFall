using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Audio
{
    // Windows, the uncommon infected, and a city that fails.
    public static partial class SoundCatalogue
    {
        private static void AddWindows(List<SoundRecipe> all)
        {
            // Splinters knocked out of a frame: no pane is left to give way, so only the pieces ring.
            One(all, "glass_clear", SoundBus.Effects, 0.9f, -22f, (v, k) =>
            {
                for (int i = 0; i < 4; i++) v.Burst(0.02f + i * 0.13f, 0.0006f, 0.006f, 2600f, 12000f, 0.5f);
                v.Grains(0.02f, 0.75f, 60f, 2600f, 9500f, 0.1f, 0.5f, 0.6f);
            }, new SoundShape(3000f, 10500f), takes: 2, priority: 45, reach: 30f);
            // The flat of a hand on a pane that holds: the whole sheet hums and rattles in its putty.
            One(all, "glass_tap", SoundBus.Effects, 0.42f, -20f, (v, k) =>
            {
                v.Burst(0f, 0.0008f, 0.01f, 200f, 2600f, 0.8f);
                v.Strike(0f, 0.8f, 0.05f, (176f, 1f, 0.16f), (408f, 0.8f, 0.13f), (893f, 0.5f, 0.09f), (1640f, 0.3f, 0.06f));
                for (int i = 0; i < 5; i++) v.Mode(0.02f + i * 0.021f, v.Range(2600f, 4200f), 0.12f / (1 + i), 0.02f);
            }, new SoundShape(200f, 2600f, 0.02f, 0.01f, 0.25f), takes: 3, priority: 50, reach: 45f);
            // A sash in its frame: the catch, wood rubbing on wood, and the stop at the end.
            One(all, "window", SoundBus.Effects, 0.62f, -23f, (v, k) =>
            {
                v.Strike(0f, 0.6f, 0.05f, (1720f, 1f, 0.03f), (3150f, 0.6f, 0.02f));
                var rub = new Svf(620f, 1.4, v.Rate);
                var air = new Svf(2100f, 0.8, v.Rate);
                float grip = 1f;
                v.Layer(t =>
                {
                    if (v.Chance(0.004f)) grip = v.Range(0.35f, 1f);
                    float n = v.Noise(), on = SynthVoice.Hold(t - 0.06f, 0.4f, 0.08f, 0.06f) * grip;
                    return (rub.Band(n) * 1.1f + air.Band(n) * 0.3f) * on;
                });
                v.Thump(0.47f, 150f, 92f, 0.03f, 0.0015f, 0.04f, 0.9f);
                v.Strike(0.47f, 0.5f, 0.05f, (262f, 1f, 0.09f), (540f, 0.6f, 0.06f), (1210f, 0.3f, 0.03f));
            }, new SoundShape(250f, 3400f), takes: 2, priority: 45, reach: 25f);
            // Two dozen rings run along a rail, and the cloth after them.
            One(all, "curtain", SoundBus.Effects, 0.6f, -28f, (v, k) =>
            {
                for (int i = 0; i < 24; i++) v.Mode(0.03f + 0.42f * i / 24f + v.Range(-0.006f, 0.006f), v.Range(2900f, 5200f), v.Range(0.15f, 0.4f), 0.03f);
                var f = new Svf(2600f, 0.6, v.Rate);
                v.Layer(t => f.Band(v.Noise()) * SynthVoice.Hold(t, 0.56f, 0.1f, 0.2f) * 0.6f);
            }, new SoundShape(1800f, 7000f), takes: 2, priority: 25, reach: 15f);
        }

        private static void AddKinds(List<SoundRecipe> all)
        {
            // The breath a screamer draws before it calls: long, through a throat that rattles, rising.
            One(all, "screamer_breath", SoundBus.Voices, 1.5f, -17f, (v, k) =>
            {
                v.Speak(0f, new Throat
                {
                    Seconds = 1.46f, Pitch = Line(1.46f, 120f, 210f, 380f, 0.6f), Level = t => SynthVoice.Hold(t, 1.46f, 0.3f, 0.05f) * (0.35f + 0.45f * t), Mouth = Mouth(1.46f, Vowel.Oo, Vowel.Uh, Vowel.Ae, 0.6f),
                    Size = 1.05f, Breath = 0.88f, Creak = 0.4f, Rattle = 0.55f, RattleHz = 27f, Jitter = 0.05f, Shimmer = 0.2f, Effort = 0.8f, Drive = 1.5f
                }, 1f);
            }, new SoundShape(700f, 5000f), priority: 85, reach: 45f);
            // Its scream: far higher and longer than a runner's, two voices beating against each other until it breaks.
            One(all, "screamer_scream", SoundBus.Voices, 2.6f, -9f, (v, k) =>
            {
                const float s = 2.1f;
                for (int i = 0; i < 2; i++)
                {
                    float f = i == 0 ? 690f : 727f;
                    v.Speak(0f, new Throat
                    {
                        Seconds = s, Pitch = Line(s, f * 0.7f, f * 1.72f, f * 0.98f, 0.16f, 0.02f, 8.3f), Level = t => SynthVoice.Hold(t, s, 0.04f, 0.6f), Mouth = Mouth(s, Vowel.Eh, Vowel.Ae, Vowel.Ah, 0.2f),
                        Size = 1.2f, Breath = 0.22f, Creak = 0.35f, Rattle = 0.35f, RattleHz = 71f, Jitter = 0.04f, Shimmer = 0.15f, Effort = 1f, Drive = 2.8f
                    }, i == 0 ? 1f : 0.6f);
                }
                v.Echoes((0.11f, 0.16f, 2200f), (0.27f, 0.1f, 1300f), (0.46f, 0.06f, 800f));
            }, new SoundShape(1100f, 5200f, 1.6f), priority: 92, reach: 160f);
            // Gas under a skin that creaks as it stretches.
            One(all, "body_hiss", SoundBus.Effects, 1.9f, -20f, (v, k) =>
            {
                var gas = new Svf();
                v.Layer(t =>
                {
                    float u = t / 1.9f;
                    gas.Tune(SynthVoice.Mix(1900f, 4300f, u), 1.2, v.Rate);
                    return gas.Band(v.Noise()) * SynthVoice.Hold(t, 1.88f, 0.15f, 0.03f) * (0.25f + 0.75f * u);
                });
                float at = 0.1f;
                while (at < 1.75f)
                {
                    float u = at / 1.9f;
                    v.Mode(at, 92f + 70f * u, 0.5f * (0.3f + u), 0.05f);
                    v.Mode(at, 310f + 240f * u, 0.3f * (0.3f + u), 0.03f);
                    at += v.Range(0.6f, 1.4f) / (9f + 34f * u);
                }
            }, new SoundShape(600f, 6000f), priority: 85, reach: 40f);
            // It gives: a dull wet clap, and what falls back to the ground.
            One(all, "body_burst", SoundBus.Effects, 1.3f, -11f, (v, k) =>
            {
                v.Thump(0f, 135f, 48f, 0.04f, 0.0008f, 0.08f, 1f);
                v.Burst(0f, 0.0006f, 0.03f, 150f, 2200f, 1.5f);
                v.Burst(0.01f, 0.01f, 0.16f, 900f, 5200f, 0.35f);
                v.Grains(0.05f, 1.1f, 90f, 260f, 1500f, 0.025f, 0.4f, 0.4f);
                for (int i = 0; i < 7; i++) v.Burst(v.Range(0.14f, 0.95f), 0.001f, 0.012f, 120f, 1300f, v.Range(0.2f, 0.55f));
            }, new SoundShape(150f, 3000f, 0.05f, 0.02f, 1f), takes: 2, priority: 85, reach: 70f);
        }

        private static void AddCity(List<SoundRecipe> all)
        {
            // The contactor in the street drops, and the hum of every lamp and fridge around runs down after it.
            One(all, "mains_off", SoundBus.Effects, 1.9f, -22f, (v, k) =>
            {
                v.Thump(0f, 96f, 62f, 0.03f, 0.001f, 0.06f, 0.9f);
                v.Burst(0f, 0.0008f, 0.02f, 200f, 1900f, 0.8f);
                double a = 0.0, b = 0.0, c = 0.0;
                v.Layer(t =>
                {
                    float hz = 34f + 66f * (float)Math.Exp(-t / 0.55f), on = SynthVoice.Decay(t, 0.02f, 0.5f);
                    return (v.Sine(ref a, hz) * 0.5f + v.Sine(ref b, hz * 2f) * 0.3f + v.Saw(ref c, hz * 3f) * 0.07f) * on;
                });
            }, new SoundShape(50f, 1600f), priority: 70);
            One(all, "mains_on", SoundBus.Effects, 1.6f, -22f, (v, k) =>
            {
                v.Thump(0f, 110f, 78f, 0.03f, 0.001f, 0.06f, 0.9f);
                v.Burst(0f, 0.0008f, 0.018f, 250f, 2600f, 0.9f);
                double a = 0.0, b = 0.0, c = 0.0;
                v.Layer(t =>
                {
                    float on = SynthVoice.Hold(t, 1.58f, 0.3f, 0.9f);
                    return (v.Sine(ref a, 100f) * 0.4f + v.Sine(ref b, 200f) * 0.28f + v.Saw(ref c, 300f) * 0.06f) * on;
                });
            }, new SoundShape(80f, 1800f), priority: 70);
            // Water into a basin: the jet's hiss, and the bubbles it drags under.
            One(all, "tap", SoundBus.Effects, 1.8f, -25f, (v, k) =>
            {
                v.Strike(0f, 0.25f, 0.05f, (1430f, 1f, 0.03f), (2900f, 0.6f, 0.02f));
                var jet = new Svf(3100f, 0.6, v.Rate);
                var bowl = new Svf(640f, 1.2, v.Rate);
                v.Layer(t =>
                {
                    float n = v.Noise(), on = SynthVoice.Hold(t - 0.04f, 1.7f, 0.12f, 0.4f);
                    return (jet.Band(n) * 0.5f + bowl.Band(n) * 0.45f) * on;
                });
                for (int i = 0; i < 90; i++)
                {
                    float at = v.Range(0.1f, 1.5f), hz = v.Range(380f, 1500f);
                    v.Thump(at, hz * 0.85f, hz * 1.2f, 0.02f, 0.002f, 0.01f, v.Range(0.08f, 0.3f));
                }
            }, new SoundShape(700f, 5000f), priority: 40, reach: 15f);
            // A bronze bell of about 260 Hz: hum, prime, tierce, quint and nominal, each dying at its own pace.
            One(all, "church_bell", SoundBus.Ambience, 5.5f, -15f, (v, k) =>
            {
                v.Burst(0f, 0.0006f, 0.012f, 1200f, 6500f, 0.6f);
                (float Hz, float Amp, float Ring)[] partials =
                {
                    (131f, 0.5f, 9f), (261f, 0.55f, 6f), (312.5f, 0.5f, 5f), (314.1f, 0.25f, 5f), (393f, 0.25f, 3.4f), (524f, 0.6f, 4f), (526.4f, 0.25f, 4f), (786f, 0.3f, 2f), (1062f, 0.24f, 1.5f),
                    (1411f, 0.14f, 0.9f), (1829f, 0.09f, 0.6f)
                };
                // Two pairs lie a little apart, as they do in a cast bell: that is its slow beat.
                foreach ((float hz, float amp, float ring) in partials) v.Mode(0f, hz, amp, ring, 0.002f);
                v.Echoes((0.19f, 0.12f, 1200f), (0.43f, 0.08f, 700f));
                v.Through((t, x) => x * SynthVoice.Hold(t + 0.5f, 6f, 0.1f, 1.6f));
            }, new SoundShape(200f, 1400f), priority: 55, reach: 480f, rate: 22050);
            // Shots across half a district: no crack left of them, only the knock and what the fronts give back.
            One(all, "far_shots", SoundBus.Effects, 3.4f, -17f, (v, k) =>
            {
                float at = 0.02f;
                int shots = k == 0 ? 5 : k == 1 ? 9 : 3;
                for (int i = 0; i < shots; i++)
                {
                    float amp = v.Range(0.75f, 1f);
                    v.Burst(at, 0.002f, 0.03f, 90f, 700f, amp);
                    v.Thump(at, 120f, 58f, 0.03f, 0.002f, 0.05f, 0.7f * amp);
                    // A burst from one weapon, or somebody who aims.
                    at += k == 1 ? (i == 4 ? 0.62f : 0.1f) : v.Range(0.22f, 0.6f);
                }
                v.Echoes((0.17f, 0.4f, 420f), (0.36f, 0.28f, 320f), (0.71f, 0.18f, 240f));
                v.Tail(1.3f, 0.35f, 500f);
                v.Pass(45f, 900f);
            }, new SoundShape(60f, 800f), takes: 3, priority: 55, reach: 520f, rate: 22050);
            // The arc's buzz, the bang, and the oil taking fire.
            One(all, "transformer", SoundBus.Effects, 3f, -11f, (v, k) =>
            {
                double p = 0.0;
                var arc = new Svf(2600f, 0.7, v.Rate);
                v.Layer(t => t > 0.42f ? 0f : (v.Square(ref p, 100f) * 0.35f + arc.Band(v.Noise()) * (Math.Sin(2.0 * Math.PI * 100.0 * t) > 0.2 ? 0.9f : 0.1f)) * SynthVoice.Hold(t, 0.42f, 0.05f, 0.01f));
                v.Burst(0.42f, 0.0004f, 0.03f, 300f, 8000f, 2f);
                v.Thump(0.42f, 150f, 44f, 0.07f, 0.001f, 0.2f, 1.2f);
                var f = new Svf();
                v.Layer(t =>
                {
                    f.Tune(SynthVoice.Mix(1500f, 180f, (t - 0.42f) / 0.9f), 0.7, v.Rate);
                    return f.Low(v.Noise()) * SynthVoice.Decay(t - 0.42f, 0.003f, 0.5f) * 2.2f;
                });
                v.Grains(0.55f, 2.2f, 70f, 1500f, 7000f, 0.012f, 0.3f, 0.5f);
                v.Echoes((0.16f, 0.14f, 1000f), (0.38f, 0.09f, 600f));
                v.Through((t, x) => SynthVoice.Soft(x * 1.3f));
            }, new SoundShape(100f, 3200f), priority: 80, reach: 320f);
            // A house on fire: the roar of the draught under the crackle, timbers going now and then.
            One(all, "loop_blaze", SoundBus.Effects, 8f, -17f, (v, k) =>
            {
                var low = new Svf(190f, 0.6, v.Rate);
                var mid = new Svf(900f, 0.6, v.Rate);
                float gust = 0f;
                v.Layer(t =>
                {
                    gust += (v.Noise() - gust) * 0.0006f;
                    float n = v.Noise(), draught = 1f + 16f * gust;
                    return low.Low(n) * 1.6f * draught + mid.Band(n) * 0.3f * draught;
                });
                for (int i = 0; i < 170; i++)
                {
                    float size = v.Range(0f, 1f);
                    size *= size;
                    v.Burst(v.Range(0f, 8f), 0.0004f, 0.002f + 0.006f * size, 600f, 7000f, 0.4f + 1.4f * size);
                }
                for (int i = 0; i < 3; i++)
                {
                    float at = 1.1f + i * 2.6f + v.Range(-0.5f, 0.5f);
                    v.Thump(at, 120f, 52f, 0.04f, 0.002f, 0.12f, 1f);
                    v.Strike(at, 0.6f, 0.1f, (240f, 1f, 0.12f), (560f, 0.7f, 0.08f));
                }
            }, new SoundShape(150f, 3800f), priority: 50, reach: 75f, loop: true, rate: 22050);
        }
    }
}
