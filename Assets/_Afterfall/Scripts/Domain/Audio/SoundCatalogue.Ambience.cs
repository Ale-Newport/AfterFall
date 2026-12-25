using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Audio
{
    // Weather, the beds each kind of land has by day and night, and single sounds from far away.
    public static partial class SoundCatalogue
    {
        private static void AddWeather(List<SoundRecipe> all)
        {
            Wide(all, "loop_wind", SoundBus.Ambience, 19f, -30f, v => Wind(v, 210f, 520f, 0.55f, 0.18f), null, new SoundShape(100f, 1800f));
            // Round corners, wires and eaves: the storm finds something to whistle on.
            Wide(all, "loop_storm", SoundBus.Ambience, 23f, -24f, v =>
            {
                Wind(v, 190f, 700f, 0.7f, 0.35f);
                Howl(v, 430f, 0.16f);
                Howl(v, 660f, 0.09f);
            }, null, new SoundShape(120f, 2200f));
            Wide(all, "loop_rain", SoundBus.Ambience, 11f, -26f, v =>
            {
                var high = new Svf(1500f, 0.6, v.Rate);
                var body = new Svf(520f, 0.6, v.Rate);
                v.Layer(t =>
                {
                    float n = v.Noise();
                    return high.High(n) * 0.42f + body.Band(n) * 0.22f;
                }, 0.6f);
                // The nearer drops one by one.
                for (int i = 0; i < 900; i++) v.Mode(v.Range(0f, 11f), v.Range(1400f, 7500f), v.Range(0.05f, 0.5f), 0.006f);
            }, null, new SoundShape(2200f, 7000f));
            // Under a roof: the drops drum on it and the hiss stays outside.
            Wide(all, "loop_rain_roof", SoundBus.Ambience, 11f, -27f, v =>
            {
                var low = new Svf(480f, 0.6, v.Rate);
                v.Layer(t => low.Low(v.Noise()) * 0.8f, 0.6f);
                for (int i = 0; i < 1300; i++)
                {
                    float hz = v.Range(170f, 900f);
                    v.Mode(v.Range(0f, 11f), hz, v.Range(0.06f, 0.42f), v.Range(0.012f, 0.035f));
                }
            }, null, new SoundShape(200f, 1800f));
            // On the thin steel over the driver's head.
            Wide(all, "loop_rain_car", SoundBus.Ambience, 9f, -24f, v =>
            {
                var low = new Svf(900f, 0.6, v.Rate);
                v.Layer(t => low.Band(v.Noise()) * 0.5f, 0.6f);
                for (int i = 0; i < 1500; i++)
                {
                    float at = v.Range(0f, 9f), a = v.Range(0.08f, 0.6f);
                    v.Mode(at, v.Range(380f, 640f), a, 0.03f);
                    v.Mode(at, v.Range(1100f, 2600f), a * 0.6f, 0.014f);
                }
            }, null, new SoundShape(400f, 2800f));
            One(all, "thunder", SoundBus.Ambience, 7f, -14f, (v, k) =>
            {
                // The channel is kilometres long: its parts arrive one after another.
                var f = new Svf(120f, 0.7, v.Rate);
                var claps = new (float At, float Amp)[9];
                for (int i = 0; i < claps.Length; i++) claps[i] = (v.Range(0f, 3.4f), v.Range(0.35f, 1f));
                claps[0] = (0.15f, 1f);
                float swell = 0f;
                v.Layer(t =>
                {
                    float level = 0f;
                    foreach ((float at, float amp) in claps) level += amp * SynthVoice.Decay(t - at, 0.12f, 0.75f);
                    swell += (v.Noise() - swell) * 0.0012f;
                    f.Tune(SynthVoice.Mix(210f, 60f, t / 5f), 0.7, v.Rate);
                    return f.Low(v.Noise()) * level * (1f + 9f * swell) * SynthVoice.Smooth((7f - t) / 2f);
                });
            }, new SoundShape(25f, 500f, 4.2f), takes: 3, priority: 80, rate: 22050);
            One(all, "thunder_crack", SoundBus.Ambience, 5f, -8f, (v, k) =>
            {
                for (int i = 0; i < 7; i++) v.Burst(i == 0 ? 0f : v.Range(0.01f, 0.22f), 0.0004f, 0.03f, 300f, 5200f, i == 0 ? 1.4f : v.Range(0.4f, 1f));
                v.Thump(0f, 85f, 30f, 0.1f, 0.002f, 0.4f, 1.5f);
                var f = new Svf();
                v.Layer(t =>
                {
                    f.Tune(SynthVoice.Mix(1400f, 90f, t / 1.1f), 0.7, v.Rate);
                    return f.Low(v.Noise()) * SynthVoice.Decay(t, 0.01f, 1.05f) * 2.6f;
                });
                v.Through((t, x) => SynthVoice.Soft(x * 1.5f) * SynthVoice.Smooth((5f - t) / 1.5f));
            }, new SoundShape(100f, 2200f, 0.4f), takes: 2, priority: 92);
        }

        /// <summary>Moving air: gusts that come and go, brighter the harder they blow.</summary>
        private static void Wind(SynthVoice v, float low, float high, float gusty, float hiss)
        {
            var f = new Svf(low, 0.7, v.Rate);
            var h = new Svf(2600f, 0.6, v.Rate);
            float n1 = (float)Math.Round(v.Seconds / 7.3f), n2 = (float)Math.Round(v.Seconds / 3.1f), a = v.Range(0f, 6.28f), b = v.Range(0f, 6.28f);
            float gust = 0f;
            int step = 0;
            v.Layer(t =>
            {
                if ((step++ & 63) == 0)
                {
                    float u = 6.2832f * t / v.Seconds;
                    gust = 0.5f + 0.32f * (float)Math.Sin(n1 * u + a) + 0.18f * (float)Math.Sin(n2 * u + b);
                    f.Tune(SynthVoice.Mix(low, high, gust * gust), 0.7, v.Rate);
                }
                float n = v.Noise(), level = 1f - gusty + gusty * gust * 1.6f;
                return f.Low(n) * level + h.Band(n) * hiss * gust * gust * 0.5f;
            }, 1.2f);
        }

        /// <summary>A thin tone the wind draws from an edge.</summary>
        private static void Howl(SynthVoice v, float hz, float amp)
        {
            var f = new Svf(hz, 18.0, v.Rate);
            float n1 = (float)Math.Round(v.Seconds / 5.7f), n2 = (float)Math.Round(v.Seconds / 2.3f), a = v.Range(0f, 6.28f), b = v.Range(0f, 6.28f), level = 0f;
            int step = 0;
            v.Layer(t =>
            {
                if ((step++ & 63) == 0)
                {
                    float u = 6.2832f * t / v.Seconds, g = 0.5f + 0.35f * (float)Math.Sin(n1 * u + a) + 0.15f * (float)Math.Sin(n2 * u + b);
                    f.Tune(hz * (0.85f + 0.4f * g), 18.0, v.Rate);
                    level = g * g * g;
                }
                return f.Band(v.Noise()) * level * amp * 9f;
            }, 1f);
        }

        // ------------------------------------------------------------------ birds and beasts

        /// <summary>A whistled note that slides from one pitch to another.</summary>
        private static void Note(SynthVoice v, float at, float seconds, float from, float to, float amp, float trill = 0f, float trillHz = 0f)
        {
            int start = (int)(at * v.Rate), count = (int)(seconds * v.Rate);
            double phase = 0.0;
            for (int i = 0; i < count && start + i < v.Samples.Length; i++)
            {
                float t = i / (float)v.Rate, k = t / seconds;
                float hz = SynthVoice.Mix(from, to, k) * (1f + trill * (float)Math.Sin(2.0 * Math.PI * trillHz * t));
                phase += hz / v.Rate;
                double p = 2.0 * Math.PI * phase;
                v.Samples[start + i] += (float)(Math.Sin(p) + 0.12 * Math.Sin(2.0 * p)) * SynthVoice.Hold(t, seconds, seconds * 0.2f, seconds * 0.35f) * amp;
            }
        }

        private static void Bird(SynthVoice v, int kind, float amp)
        {
            switch (kind)
            {
                case 0: // a tit: two notes, again and again
                    for (int i = 0; i < 5; i++)
                    {
                        Note(v, i * 0.31f, 0.1f, 4650f, 4500f, amp);
                        Note(v, i * 0.31f + 0.13f, 0.12f, 3500f, 3380f, amp * 0.9f);
                    }
                    break;
                case 1: // a chaffinch: a falling run and a flourish
                    for (int i = 0; i < 11; i++) Note(v, i * 0.105f, 0.075f, 5200f - i * 190f, 4300f - i * 160f, amp * (0.6f + 0.04f * i));
                    Note(v, 1.18f, 0.12f, 2700f, 4200f, amp);
                    Note(v, 1.32f, 0.16f, 4100f, 2500f, amp);
                    break;
                case 2: // a blackbird: slow, round phrases
                    float at = 0f;
                    for (int i = 0; i < 5; i++)
                    {
                        float a = v.Range(1750f, 2700f), b = a * v.Range(0.82f, 1.25f), s = v.Range(0.13f, 0.3f);
                        Note(v, at, s, a, b, amp, 0.008f, 24f);
                        at += s + v.Range(0.02f, 0.12f);
                    }
                    Note(v, at, 0.22f, 4200f, 5600f, amp * 0.35f, 0.08f, 55f);
                    break;
                case 3: // a wood pigeon
                    float[] when = { 0f, 0.42f, 1.02f, 1.62f, 1.95f }, how = { 0.3f, 0.5f, 0.48f, 0.24f, 0.26f };
                    for (int i = 0; i < 5; i++)
                    {
                        Note(v, when[i], how[i], 505f, 470f, amp * 1.2f, 0.012f, 21f);
                        v.Burst(when[i], how[i] * 0.4f, how[i] * 0.2f, 380f, 700f, amp * 0.5f);
                    }
                    break;
                case 4: // a sparrow
                    for (int i = 0; i < 4; i++) Note(v, i * 0.24f + v.Range(0f, 0.05f), 0.07f, 3300f, 4600f, amp);
                    break;
                default: // a lark, high up and without a pause
                    float t = 0f;
                    while (t < 3.4f)
                    {
                        float s = v.Range(0.03f, 0.09f), hz = v.Range(3000f, 6200f);
                        Note(v, t, s, hz, hz * v.Range(0.75f, 1.3f), amp * v.Range(0.4f, 1f));
                        t += s + v.Range(0.005f, 0.04f);
                    }
                    break;
            }
        }

        private static readonly float[] BirdSeconds = { 1.8f, 1.6f, 2.4f, 2.4f, 1.2f, 3.6f };

        private static void Birds(SynthVoice chance, PlaceEvent put, float seconds, int calls, float amp, params int[] kinds)
        {
            for (int i = 0; i < calls; i++)
            {
                int kind = kinds[chance.Pick(kinds.Length)];
                float far = chance.Range(0.15f, 1f), dull = SynthVoice.Mix(3500f, 9500f, far);
                put((i + chance.Range(0f, 0.8f)) * seconds / calls, BirdSeconds[kind], chance.Range(-0.95f, 0.95f), v =>
                {
                    Bird(v, kind, amp * far);
                    v.Pass(300f, dull);
                    v.Echoes((0.09f, 0.22f * (1.2f - far), 2600f), (0.23f, 0.14f * (1.2f - far), 1800f));
                });
            }
        }

        private static void AddAmbience(List<SoundRecipe> all)
        {
            Wide(all, "bed_forest_day", SoundBus.Ambience, 27f, -33f, v =>
            {
                Wind(v, 260f, 900f, 0.6f, 0.5f);
                Foliage(v, 0.35f);
            }, (c, put) => Birds(c, put, 27f, 13, 0.28f, 0, 1, 2, 3, 1, 2), new SoundShape(300f, 4200f));
            Wide(all, "bed_meadow", SoundBus.Ambience, 25f, -34f, v =>
            {
                Wind(v, 230f, 800f, 0.65f, 0.5f);
                Insects(v, 5200f, 0.045f);
            }, (c, put) => Birds(c, put, 25f, 7, 0.24f, 5, 4, 5, 3), new SoundShape(300f, 4600f));
            Wide(all, "bed_night", SoundBus.Ambience, 23f, -36f, v =>
            {
                Wind(v, 170f, 420f, 0.4f, 0.1f);
                Crickets(v, 7, 0.16f);
            }, null, new SoundShape(500f, 5200f));
            Wide(all, "bed_marsh", SoundBus.Ambience, 21f, -33f, v =>
            {
                Wind(v, 200f, 600f, 0.5f, 0.4f);
                for (int i = 0; i < 70; i++)
                {
                    float hz = v.Range(300f, 900f);
                    v.Thump(v.Range(0f, 21f), hz, hz * 1.5f, 0.02f, 0.004f, 0.012f, v.Range(0.05f, 0.2f));
                }
            }, (c, put) =>
            {
                for (int i = 0; i < 16; i++)
                {
                    float hz = c.Range(420f, 1150f), pulses = c.Range(5f, 12f), amp = c.Range(0.08f, 0.3f);
                    put((i + c.Range(0f, 0.8f)) * 21f / 16f, 1.2f, c.Range(-0.9f, 0.9f), v =>
                    {
                        for (int p = 0; p < (int)pulses; p++)
                        {
                            v.Mode(p * 0.045f, hz, amp, 0.05f);
                            v.Mode(p * 0.045f, hz * 2.3f, amp * 0.6f, 0.03f);
                        }
                    });
                }
            }, new SoundShape(250f, 3000f));
            Wide(all, "bed_mountain", SoundBus.Ambience, 29f, -31f, v =>
            {
                Wind(v, 190f, 760f, 0.85f, 0.35f);
                Howl(v, 520f, 0.07f);
            }, null, new SoundShape(120f, 2200f));
            Wide(all, "bed_dry", SoundBus.Ambience, 24f, -33f, v =>
            {
                Wind(v, 240f, 700f, 0.75f, 0.9f);
                Insects(v, 6400f, 0.02f);
            }, null, new SoundShape(200f, 3800f));
            Wide(all, "bed_surf", SoundBus.Ambience, 26f, -29f, v =>
            {
                // Three waves of nearly nine seconds: the swell, the break, and the water drawing back over the stones.
                var low = new Svf(170f, 0.7, v.Rate);
                var foam = new Svf(950f, 0.5, v.Rate);
                var back = new Svf(2300f, 0.8, v.Rate);
                float shift = v.Range(-0.02f, 0.02f);
                v.Layer(t =>
                {
                    float u = t / 26f * 3f + shift;
                    u -= (float)Math.Floor(u);
                    float n = v.Noise(), swell = SynthVoice.Bell(u, 0.62f), brk = u < 0.3f ? 0f : SynthVoice.Decay(u - 0.3f, 0.035f, 0.13f), pull = SynthVoice.Bell(u - 0.42f, 0.55f);
                    return low.Low(n) * (0.35f + 1.3f * swell) + foam.Band(n) * brk * 1.5f + back.Band(n) * pull * 0.24f + foam.Band(n) * 0.05f;
                }, 0.8f);
            }, null, new SoundShape(300f, 3600f));
            Wide(all, "bed_city_live", SoundBus.Ambience, 28f, -32f, v =>
            {
                // Streets away: tyres and engines run together into one breath, over the hum of ventilation.
                var road = new Svf(330f, 0.6, v.Rate);
                var tyre = new Svf(950f, 0.6, v.Rate);
                double hum = 0.0;
                float n1 = v.Range(0f, 6.28f), n2 = v.Range(0f, 6.28f), hz = v.Whole(100f);
                v.Layer(t =>
                {
                    float u = 6.2832f * t / 28f, flow = 0.75f + 0.2f * (float)Math.Sin(3f * u + n1) + 0.12f * (float)Math.Sin(7f * u + n2), n = v.Noise();
                    return road.Low(n) * flow + tyre.Band(n) * 0.17f * flow * flow + v.Sine(ref hum, hz) * 0.012f;
                }, 1f);
            }, (c, put) =>
            {
                for (int i = 0; i < 5; i++)
                {
                    float hz = c.Range(330f, 470f), long_ = c.Range(0.2f, 0.7f), amp = c.Range(0.03f, 0.08f);
                    put((i + c.Range(0f, 0.8f)) * 28f / 5f, 1.6f, c.Range(-0.9f, 0.9f), v =>
                    {
                        double p = 0.0, q = 0.0;
                        v.Layer(t => (v.Saw(ref p, hz) + v.Saw(ref q, hz * 1.26f)) * amp * SynthVoice.Hold(t, long_, 0.02f, 0.06f));
                        v.Pass(250f, 1300f);
                        v.Echoes((0.16f, 0.35f, 900f), (0.37f, 0.2f, 700f));
                    });
                }
                Birds(c, put, 28f, 4, 0.1f, 4, 3, 4);
            }, new SoundShape(120f, 2600f));
            Wide(all, "bed_city_dead", SoundBus.Ambience, 31f, -36f, v =>
            {
                Wind(v, 150f, 480f, 0.75f, 0.22f);
                Howl(v, 290f, 0.05f);
            }, (c, put) =>
            {
                for (int i = 0; i < 9; i++)
                {
                    int what = i % 3;
                    float amp = c.Range(0.05f, 0.16f);
                    put((i + c.Range(0f, 0.85f)) * 31f / 9f, 2.2f, c.Range(-0.95f, 0.95f), v =>
                    {
                        if (what == 0) Creak(v, 0f, v.Range(0.7f, 1.5f), v.Range(180f, 420f), amp); // a sign on its hinges
                        else if (what == 1)
                            for (int k = 0; k < 3; k++) v.Strike(k * v.Range(0.35f, 0.6f), amp, 0.05f, (520f, 1f, 0.5f), (1240f, 0.6f, 0.35f), (2300f, 0.3f, 0.2f)); // a rope against a pole
                        else
                            for (int k = 0; k < 22; k++) v.Burst(v.Range(0f, 1.4f), 0.001f, 0.01f, 1200f, 5200f, amp * v.Range(0.3f, 1.2f)); // paper along the kerb
                        v.Pass(120f, 3000f);
                        v.Echoes((0.12f, 0.35f, 1300f), (0.31f, 0.25f, 900f), (0.62f, 0.12f, 600f));
                    });
                }
            }, new SoundShape(100f, 2400f));
            // Indoors nothing is ever quite silent.
            Wide(all, "bed_room", SoundBus.Ambience, 17f, -44f, v =>
            {
                var f = new Svf(140f, 0.6, v.Rate);
                var g = new Svf(700f, 0.6, v.Rate);
                v.Layer(t =>
                {
                    float n = v.Noise();
                    return f.Low(n) + g.Band(n) * 0.02f;
                }, 1f);
            }, null, new SoundShape(40f, 1500f));
        }

        private static void Foliage(SynthVoice v, float amp)
        {
            var f = new Svf(4200f, 0.5, v.Rate);
            float n1 = (float)Math.Round(v.Seconds / 6.1f), a = v.Range(0f, 6.28f), level = 0f;
            int step = 0;
            v.Layer(t =>
            {
                if ((step++ & 63) == 0)
                {
                    float g = 0.5f + 0.5f * (float)Math.Sin(n1 * 6.2832f * t / v.Seconds + a);
                    level = 0.15f + 0.85f * g * g;
                }
                return f.Band(v.Noise()) * level * amp;
            }, 1f);
        }

        private static void Insects(SynthVoice v, float hz, float amp)
        {
            var f = new Svf(hz, 9.0, v.Rate);
            v.Layer(t => f.Band(v.Noise()) * amp * (0.5f + 0.5f * (float)Math.Sin(2.0 * Math.PI * 47.0 * t)) * 5f, 0.6f);
        }

        /// <summary>Field crickets: short trains of three pulses, each animal at its own pitch and pace.</summary>
        private static void Crickets(SynthVoice v, int count, float amp)
        {
            for (int c = 0; c < count; c++)
            {
                float hz = v.Range(4050f, 5000f), near = v.Range(0.15f, 1f);
                int chirps = (int)(v.Seconds / v.Range(0.42f, 0.8f));
                float every = v.Seconds / chirps, at0 = v.Range(0f, every);
                for (int i = 0; i < chirps; i++)
                {
                    if (v.Chance(0.12f)) continue;
                    for (int p = 0; p < 3; p++) v.Mode(at0 + i * every + p * 0.032f, hz, amp * near, 0.03f, 0.004f);
                }
            }
        }

        /// <summary>Single sounds from far off. None of them sounds like the infected: what is heard of those is always real.</summary>
        private static void AddDistant(List<SoundRecipe> all)
        {
            void Far(string name, float seconds, float loud, SoundShape shape, Action<SynthVoice, int> make, int takes = 3) =>
                One(all, name, SoundBus.Ambience, seconds, loud, (v, k) =>
                {
                    make(v, k);
                    v.Echoes((0.17f, 0.3f, 1500f), (0.41f, 0.2f, 1000f), (0.8f, 0.1f, 700f));
                }, shape, takes: takes, priority: 10, reach: 200f, rate: 22050);
            Far("far_crow", 2.6f, -30f, new SoundShape(700f, 3200f), (v, k) =>
            {
                for (int i = 0; i < 2 + k % 2; i++)
                    v.Speak(i * 0.52f, new Throat
                    {
                        Seconds = 0.3f, Pitch = Line(0.3f, 430f, 520f, 400f), Level = t => SynthVoice.Hold(t, 0.3f, 0.03f, 0.12f), Mouth = t => new Vowel(1150f, 1750f, 2900f), Breath = 0.35f, Creak = 0.4f,
                        Rattle = 0.5f, RattleHz = 74f, Jitter = 0.05f, Shimmer = 0.2f, Effort = 0.9f, Drive = 1.7f
                    }, 1f);
                v.Pass(500f, 3200f);
            });
            Far("far_dog", 3f, -29f, new SoundShape(300f, 2200f), (v, k) =>
            {
                float at = 0f;
                for (int i = 0; i < 3 + k; i++)
                {
                    float f = v.Range(300f, 360f);
                    v.Speak(at, new Throat
                    {
                        Seconds = 0.17f, Pitch = Line(0.17f, f, f * 1.5f, f * 0.7f, 0.3f), Level = t => SynthVoice.Hold(t, 0.17f, 0.012f, 0.09f), Mouth = t => Vowel.Between(Vowel.Oh, Vowel.Ah, t / 0.1f),
                        Breath = 0.25f, Creak = 0.3f, Rattle = 0.3f, RattleHz = 60f, Jitter = 0.04f, Shimmer = 0.15f, Effort = 0.8f, Drive = 1.6f
                    }, 1f);
                    at += v.Range(0.26f, 0.5f);
                }
                v.Pass(200f, 1800f);
            });
            Far("far_owl", 3.2f, -31f, new SoundShape(250f, 900f), (v, k) =>
            {
                float f = 390f - 18f * k;
                Note(v, 0f, 0.32f, f, f * 1.04f, 1f);
                Note(v, 1.05f, 0.12f, f, f, 0.6f);
                Note(v, 1.25f, 0.95f, f * 1.03f, f * 0.93f, 1f, 0.02f, 13f);
            });
            Far("far_gull", 2.8f, -30f, new SoundShape(900f, 3400f), (v, k) =>
            {
                for (int i = 0; i < 4 + k; i++)
                    v.Speak(i * 0.36f, new Throat
                    {
                        Seconds = 0.26f, Pitch = Line(0.26f, 820f, 1080f, 760f, 0.3f), Level = t => SynthVoice.Hold(t, 0.26f, 0.03f, 0.13f), Mouth = t => new Vowel(1300f, 2300f, 3300f), Breath = 0.2f,
                        Jitter = 0.02f, Shimmer = 0.1f, Effort = 0.9f, Drive = 1.5f
                    }, 1f - 0.12f * i);
                v.Pass(600f, 3600f);
            });
            Far("far_metal", 2.6f, -32f, new SoundShape(200f, 1800f), (v, k) =>
            {
                for (int i = 0; i < 1 + k; i++) v.Strike(i * v.Range(0.3f, 0.7f), 0.8f, 0.06f, (210f, 1f, 0.9f), (447f, 0.9f, 0.8f), (893f, 0.5f, 0.5f), (1610f, 0.25f, 0.3f));
                v.Pass(120f, 1600f);
            });
            Far("far_shot", 2.4f, -29f, new SoundShape(80f, 1100f), (v, k) =>
            {
                for (int i = 0; i < 1 + k; i++)
                {
                    float at = i * v.Range(0.35f, 0.6f);
                    v.Burst(at, 0.002f, 0.03f, 90f, 900f, 1f);
                    v.Thump(at, 110f, 55f, 0.03f, 0.003f, 0.06f, 1f);
                }
            });
            Far("far_siren", 9f, -31f, new SoundShape(500f, 1700f), (v, k) =>
            {
                double p = 0.0;
                bool wail = k != 1;
                v.Layer(t =>
                {
                    float hz = wail ? 760f + 330f * (float)Math.Sin(2.0 * Math.PI * t / 4.2) : (t % 1.3f < 0.65f ? 660f : 880f);
                    return v.Saw(ref p, hz) * SynthVoice.Hold(t, 9f, 3f, 3.5f) * 0.6f;
                });
                v.Pass(450f, 1500f);
            });
        }
    }
}
