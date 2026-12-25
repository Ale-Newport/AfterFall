using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Audio
{
    // Feet and tyres on what lies under them.
    public static partial class SoundCatalogue
    {
        /// <summary>The soles heard on each ground: "step_&lt;ground&gt;" with five versions.</summary>
        private static void AddSteps(List<SoundRecipe> all)
        {
            void Step(string ground, float seconds, float loud, SoundShape shape, Action<SynthVoice, int> make) =>
                One(all, "step_" + ground, SoundBus.Effects, seconds, loud, make, shape, takes: 5, priority: 20, reach: 28f);

            // Hard ground: the heel's click, the ball of the foot, a little grit under the sole.
            void Hard(string ground, float loud, SoundShape shape, float heel, float body, float ring, float grit) => Step(ground, 0.34f, loud, shape, (v, k) =>
            {
                float toe = 0.085f + 0.008f * k;
                v.Burst(0f, 0.0008f, 0.006f, 500f, 6000f, 0.9f);
                v.Strike(0f, 0.6f, 0.09f, (body, 1f, ring), (body * 2.3f, 0.6f, ring * 0.7f), (heel, 0.45f, ring * 0.4f));
                v.Thump(0f, 118f, 74f, 0.02f, 0.002f, 0.018f, 0.5f);
                v.Burst(toe, 0.004f, 0.012f, 350f, 3600f, 0.42f);
                v.Burst(toe, 0.02f, 0.03f, 2200f, 8000f, 0.1f * grit);
                v.Grains(0.01f, 0.2f, 150f * grit, 1800f, 7000f, 0.006f, 0.1f * grit);
            });
            Hard("asphalt", -27f, new SoundShape(700f, 5200f, 0.12f), 1700f, 205f, 0.028f, 1.2f);
            Hard("concrete", -27f, new SoundShape(600f, 4800f, 0.12f), 2100f, 230f, 0.034f, 0.7f);
            Hard("tile", -26f, new SoundShape(700f, 5200f, 0.12f), 2900f, 310f, 0.05f, 0.2f);
            // A hollow floor answers lower and longer.
            Step("wood", 0.42f, -26f, new SoundShape(120f, 2200f, 0.12f), (v, k) =>
            {
                v.Burst(0f, 0.001f, 0.007f, 300f, 3600f, 0.6f);
                v.Strike(0f, 0.9f, 0.08f, (96f, 1f, 0.12f), (171f, 0.9f, 0.1f), (318f, 0.55f, 0.07f), (640f, 0.25f, 0.04f));
                v.Strike(0.09f + 0.008f * k, 0.45f, 0.1f, (120f, 1f, 0.08f), (240f, 0.7f, 0.06f), (520f, 0.3f, 0.03f));
                if (k == 3) Creak(v, 0.1f, 0.2f, 420f, 0.12f);
            });
            Step("metal", 0.6f, -24f, new SoundShape(400f, 4200f, 0.12f), (v, k) =>
            {
                v.Burst(0f, 0.0006f, 0.005f, 600f, 7000f, 0.7f);
                v.Strike(0f, 0.6f, 0.06f, (187f, 0.9f, 0.3f), (433f, 0.9f, 0.32f), (902f, 0.7f, 0.22f), (1710f, 0.5f, 0.14f), (2960f, 0.3f, 0.08f));
                v.Strike(0.09f, 0.3f, 0.06f, (215f, 0.9f, 0.2f), (520f, 0.8f, 0.18f), (1240f, 0.4f, 0.1f));
            });
            // Loose ground: grains that slide against each other, under the heel and then under the toes.
            void Loose(string ground, float seconds, float loud, SoundShape shape, float low, float high, float perSecond, float ring, float grain, float thud, float hiss) => Step(ground, seconds, loud, shape, (v, k) =>
            {
                float toe = 0.1f + 0.01f * k;
                v.Thump(0f, 95f, 55f, 0.02f, 0.004f, 0.024f, thud);
                v.Grains(0f, 0.12f, perSecond, low, high, ring, grain, 0.7f);
                v.Grains(toe, 0.16f, perSecond * 0.8f, low, high, ring, grain * 0.8f, 0.6f);
                v.Burst(0f, 0.012f, 0.026f, low, high, hiss);
                v.Burst(toe, 0.02f, 0.035f, low, high, hiss * 0.8f);
            });
            Loose("gravel", 0.42f, -24f, new SoundShape(1700f, 7000f, 0.25f), 1300f, 7500f, 900f, 0.007f, 0.5f, 0.35f, 0.16f);
            Loose("dirt", 0.32f, -28f, new SoundShape(200f, 3600f, 0.2f), 400f, 2800f, 260f, 0.005f, 0.14f, 0.8f, 0.28f);
            Loose("sand", 0.38f, -29f, new SoundShape(600f, 5000f, 0.2f), 900f, 5200f, 300f, 0.002f, 0.05f, 0.5f, 0.42f);
            Loose("snow", 0.44f, -27f, new SoundShape(700f, 5200f, 0.25f), 800f, 4600f, 700f, 0.006f, 0.3f, 0.35f, 0.3f);
            // Blades brushing past the shoe, no hard edge anywhere.
            Step("grass", 0.36f, -30f, new SoundShape(1200f, 7000f, 0.25f), (v, k) =>
            {
                v.Thump(0f, 90f, 58f, 0.02f, 0.005f, 0.022f, 0.4f);
                v.Burst(0f, 0.02f, 0.04f, 1500f, 8000f, 0.5f);
                v.Burst(0.11f + 0.01f * k, 0.03f, 0.045f, 1900f, 9000f, 0.4f);
                v.Grains(0f, 0.28f, 150f, 2000f, 7500f, 0.004f, 0.12f, 0.8f);
            });
            Step("leaves", 0.42f, -26f, new SoundShape(1800f, 8000f, 0.3f), (v, k) =>
            {
                v.Thump(0f, 90f, 58f, 0.02f, 0.005f, 0.02f, 0.3f);
                for (int i = 0; i < 26; i++)
                {
                    float at = i < 14 ? v.Range(0f, 0.12f) : v.Range(0.1f, 0.32f);
                    v.Burst(at, 0.0005f, v.Range(0.0015f, 0.006f), v.Range(1200f, 3000f), v.Range(5000f, 10000f), v.Range(0.2f, 0.7f));
                }
                if (k == 2) v.Strike(0.05f, 0.7f, 0.1f, (1100f, 1f, 0.025f), (2300f, 0.7f, 0.015f));
            });
            Step("mud", 0.46f, -26f, new SoundShape(150f, 2600f, 0.3f), (v, k) =>
            {
                v.Thump(0f, 100f, 58f, 0.02f, 0.004f, 0.03f, 0.8f);
                v.Burst(0f, 0.01f, 0.03f, 200f, 1500f, 0.8f);
                // The sole pulled free.
                float suck = 0.17f + 0.015f * k;
                v.Thump(suck, 210f, 520f, 0.03f, 0.02f, 0.02f, 0.5f);
                v.Burst(suck, 0.025f, 0.022f, 500f, 3200f, 0.4f);
            });
            Step("water", 0.6f, -23f, new SoundShape(500f, 5000f, 0.35f), (v, k) =>
            {
                v.Burst(0f, 0.012f, 0.05f, 400f, 4500f, 1f);
                v.Burst(0.13f, 0.03f, 0.07f, 700f, 6500f, 0.5f);
                for (int i = 0; i < 22; i++)
                {
                    float hz = v.Range(420f, 1500f);
                    v.Thump(v.Range(0.02f, 0.45f), hz * 0.8f, hz * 1.35f, 0.012f, 0.002f, 0.01f, v.Range(0.1f, 0.35f));
                }
            });
            // Puddles and wet paving over whatever step it is.
            Step("wet", 0.3f, -29f, new SoundShape(1500f, 8000f, 0.2f), (v, k) =>
            {
                v.Burst(0f, 0.004f, 0.018f, 1500f, 8500f, 0.8f);
                v.Burst(0.09f + 0.008f * k, 0.01f, 0.03f, 2200f, 9500f, 0.5f);
                v.Grains(0.01f, 0.2f, 120f, 1500f, 5000f, 0.004f, 0.12f);
            });
            Step("glass", 0.4f, -24f, new SoundShape(3000f, 10000f, 0.3f), (v, k) =>
            {
                v.Thump(0f, 110f, 70f, 0.02f, 0.002f, 0.015f, 0.3f);
                v.Grains(0f, 0.3f, 260f, 2600f, 11000f, 0.03f, 0.4f, 0.6f);
            });
            // The plain names of old: a shoe on nothing in particular.
            One(all, "step", SoundBus.Effects, 0.2f, -28f, (v, k) =>
            {
                v.Thump(0f, 100f + 8f * k, 62f, 0.02f, 0.003f, 0.02f, 0.8f);
                v.Burst(0f, 0.002f, 0.018f, 200f, 2400f, 0.7f);
            }, new SoundShape(150f, 2600f, 0.08f), takes: 3, priority: 20, reach: 28f);
            One(all, "land", SoundBus.Effects, 0.5f, -20f, (v, k) =>
            {
                v.Thump(0f, 140f, 68f, 0.03f, 0.002f, 0.05f, 0.7f);
                v.Burst(0f, 0.002f, 0.025f, 120f, 1500f, 1f);
                v.Thump(0.05f, 105f, 55f, 0.03f, 0.002f, 0.045f, 0.7f);
                v.Burst(0.08f, 0.03f, 0.06f, 1400f, 6000f, 0.12f);
            }, new SoundShape(80f, 2000f, 0.12f, 0.03f, 0.3f), takes: 2, priority: 35, reach: 30f);
            // Straps, buckles and what is in the pack.
            One(all, "gear", SoundBus.Effects, 0.4f, -31f, (v, k) =>
            {
                v.Burst(0f, 0.02f, 0.04f, 900f, 5000f, 0.35f);
                for (int i = 0; i < 4; i++)
                    v.Strike(v.Range(0f, 0.2f), v.Range(0.2f, 0.6f), 0.2f, (1900f, 0.6f, 0.04f), (3300f, 0.7f, 0.03f), (5400f, 0.4f, 0.02f));
                v.Thump(0.02f, 140f, 100f, 0.02f, 0.005f, 0.02f, 0.4f);
            }, new SoundShape(900f, 6500f), takes: 4, priority: 12, reach: 12f);
            One(all, "drag", SoundBus.Effects, 0.7f, -29f, (v, k) =>
            {
                // A foot pulled along behind.
                var f = new Svf(1300f, 0.8, v.Rate);
                float grit = 0f;
                v.Layer(t =>
                {
                    if (v.Chance(0.01f)) grit = v.Range(0.3f, 1f);
                    grit *= 0.996f;
                    return f.Band(v.Noise()) * grit * SynthVoice.Hold(t, 0.62f, 0.12f, 0.25f);
                });
                v.Thump(0.55f, 100f, 60f, 0.02f, 0.003f, 0.02f, 0.4f);
            }, new SoundShape(500f, 4200f), takes: 4, priority: 18, reach: 22f);
        }

        /// <summary>Engine speeds the loops are made at (rpm); between them two are mixed, so none is ever stretched far.</summary>
        public static readonly int[] EngineSpeeds = { 900, 2000, 3500, 5200 };

        /// <summary>The kinds of engine: a four-cylinder car, a pickup's six, a quad bike's single.</summary>
        public static readonly string[] EngineKinds = { "four", "six", "single" };

        public static string EngineLoop(string kind, int speed, bool load) => $"loop_engine_{kind}_{EngineSpeeds[speed]}{(load ? "_load" : "_coast")}";

        private static void AddEngines(List<SoundRecipe> all)
        {
            foreach (string kind in EngineKinds)
                for (int s = 0; s < EngineSpeeds.Length; s++)
                    foreach (bool load in new[] { true, false })
                    {
                        int rpm = EngineSpeeds[s], cylinders = kind == "four" ? 4 : kind == "six" ? 6 : 1;
                        // Whole turns of the camshaft in the loop, so it closes on itself.
                        float seconds = (float)(Math.Round(1.6 * rpm / 120.0) * 120.0 / rpm);
                        string made = kind;
                        bool under = load;
                        One(all, EngineLoop(kind, s, load), SoundBus.Vehicles, seconds, load ? -18f : -22f, (v, k) => Engine(v, made, cylinders, rpm, under),
                            new SoundShape(60f, 3200f), priority: 80, reach: 70f, loop: true, rate: 22050);
                    }
            // Plain names: an idling four-cylinder, whose pitch the source raises.
            One(all, "loop_engine", SoundBus.Vehicles, (float)(Math.Round(1.6 * 900 / 120.0) * 120.0 / 900), -21f, (v, k) => Engine(v, "four", 4, 900, false),
                new SoundShape(60f, 3000f), priority: 80, reach: 60f, loop: true, rate: 22050);
            One(all, "engine_start", SoundBus.Vehicles, 1.5f, -18f, (v, k) =>
            {
                // The starter's gear whines and labours at every compression, then the engine catches and races.
                double whine = 0.0, run = 0.0;
                var body = new Svf(190f, 1.4, v.Rate);
                var gear = new Svf(1500f, 1.0, v.Rate);
                v.Layer(t =>
                {
                    float crank = SynthVoice.Hold(t, 0.85f, 0.02f, 0.05f), labour = 0.65f + 0.35f * (float)Math.Sin(2.0 * Math.PI * 7.5 * t);
                    float y = gear.Band(v.Saw(ref whine, 330f * (0.85f + 0.15f * labour))) * crank * 0.6f * (1.3f - labour) + body.Low(v.Noise()) * crank * labour * 0.9f;
                    float on = SynthVoice.Smooth((t - 0.72f) / 0.12f), rpm = 900f + 1300f * SynthVoice.Bell(t - 0.72f, 0.8f);
                    run += rpm / 30.0 / v.Rate;
                    float p = (float)(run % 1.0), pulse = (float)(Math.Exp(-p * 7.0) - Math.Exp(-p * 40.0));
                    return y + body.Low(pulse * (1.8f + 0.6f * v.Noise())) * on * 1.4f + pulse * on * 0.3f;
                });
                v.Through((t, x) => SynthVoice.Soft(x * 1.3f) * SynthVoice.Hold(t, 1.5f, 0.005f, 0.35f));
            }, new SoundShape(100f, 3200f), priority: 75, reach: 60f, rate: 22050);
            One(all, "engine_stop", SoundBus.Vehicles, 0.9f, -21f, (v, k) =>
            {
                double run = 0.0;
                var body = new Svf(170f, 1.4, v.Rate);
                v.Layer(t =>
                {
                    run += SynthVoice.Mix(900f, 180f, t / 0.6f) / 30.0 / v.Rate;
                    float p = (float)(run % 1.0), pulse = (float)(Math.Exp(-p * 8.0) - Math.Exp(-p * 40.0));
                    return body.Low(pulse * (1.8f + 0.5f * v.Noise())) * SynthVoice.Smooth((0.75f - t) / 0.35f);
                });
                v.Thump(0.62f, 70f, 45f, 0.03f, 0.004f, 0.05f, 0.5f);
            }, new SoundShape(50f, 2200f), priority: 60, reach: 50f, rate: 22050);
            One(all, "engine_fail", SoundBus.Vehicles, 1.3f, -19f, (v, k) =>
            {
                double whine = 0.0;
                var body = new Svf(190f, 1.4, v.Rate);
                var gear = new Svf(1400f, 1.0, v.Rate);
                v.Layer(t =>
                {
                    float slow = SynthVoice.Mix(1f, 0.55f, t / 1.2f), on = SynthVoice.Hold(t, 1.25f, 0.02f, 0.12f), labour = 0.6f + 0.4f * (float)Math.Sin(2.0 * Math.PI * 7.0 * t * (1f - 0.18f * t));
                    return gear.Band(v.Saw(ref whine, 310f * slow * (0.8f + 0.2f * labour))) * on * 0.6f * (1.4f - labour) + body.Low(v.Noise()) * on * labour * 0.9f;
                });
            }, new SoundShape(100f, 3200f), priority: 70, reach: 45f, rate: 22050);
        }

        /// <summary>
        /// An engine at one speed. Every cylinder fires once in two turns, each a little differently, which is what gives an
        /// engine its half-order rumble; the pulses ring in the exhaust, the intake hisses with load and the valves tick.
        /// </summary>
        private static void Engine(SynthVoice v, string kind, int cylinders, int rpm, bool load)
        {
            double cycle = 120.0 / rpm; // seconds for two turns
            var strength = new float[cylinders];
            var late = new float[cylinders];
            var hiss = new float[cylinders];
            for (int c = 0; c < cylinders; c++)
            {
                strength[c] = 1f + v.Range(-0.16f, 0.16f);
                late[c] = v.Range(-0.035f, 0.035f) / cylinders;
                hiss[c] = v.Range(0.7f, 1.3f);
            }
            // The six fires in two uneven banks; the rest evenly.
            if (kind == "six")
                for (int c = 0; c < 6; c++) late[c] += c % 2 == 0 ? 0f : 0.03f;
            float open = load ? 1f : 0.45f, high = rpm / 5200f;
            float r1 = kind == "single" ? 135f : kind == "six" ? 92f : 118f, r2 = kind == "single" ? 420f : kind == "six" ? 265f : 335f;
            var pipe = new Svf(r1, 1.7, v.Rate);
            var pipe2 = new Svf(r2, 2.2, v.Rate);
            var throatF = new Svf(SynthVoice.Mix(700f, 1500f, high), 0.9, v.Rate);
            var metal = new Svf(3100f, 1.4, v.Rate);
            double sharp = load ? 9.0 : 6.0;
            float width = 1f / cylinders;
            v.Layer(t =>
            {
                double p = t / cycle;
                p -= Math.Floor(p);
                float pulse = 0f, blow = 0f, n = v.Noise();
                for (int c = 0; c < cylinders; c++)
                {
                    double since = p - (c * width + late[c]);
                    since -= Math.Floor(since);
                    double u = since / width;
                    if (u > 1.6) continue;
                    float shot = (float)(Math.Exp(-u * sharp * 0.55) - Math.Exp(-u * sharp * 5.0)) * strength[c];
                    pulse += shot;
                    blow += shot * hiss[c];
                }
                double tick = p * cylinders * 2.0 % 1.0;
                float y = pipe.Low(pulse * 1.8f) + pipe2.Band(pulse) * (0.8f + 0.5f * open) + pulse * 0.22f * open;
                y += throatF.Band(n) * blow * (0.25f + 0.75f * open) * (0.35f + 0.65f * high);
                y += metal.Band(n) * (float)Math.Exp(-tick * 14.0) * (kind == "single" ? 0.3f : 0.16f) * (0.5f + 0.5f * high);
                return SynthVoice.Soft(y * (load ? 1.7f : 1.05f));
            }, 0.25f, true);
            // What lies under this no loudspeaker plays; it would only cost loudness.
            v.Pass(42f, 9000f);
        }

        private static void AddRoad(List<SoundRecipe> all)
        {
            // Rubber that sticks and lets go some eight hundred times a second.
            One(all, "loop_skid", SoundBus.Vehicles, 2.4f, -16f, (v, k) =>
            {
                double p = 0.0, q = 0.0;
                float wander = 0f;
                var rub = new Svf(950f, 3.0, v.Rate);
                var air = new Svf(2600f, 0.8, v.Rate);
                v.Layer(t =>
                {
                    wander += (v.Noise() - wander) * 0.0025f;
                    float n = v.Noise(), hz = 830f * (1f + 1.5f * wander);
                    rub.Tune(hz * 1.05f, 3.0, v.Rate);
                    return v.Saw(ref p, hz) * 0.32f + v.Saw(ref q, hz * 1.337f) * 0.18f + rub.Band(n) * 1.1f + air.Band(n) * 0.35f;
                }, 0.3f);
                v.Pass(350f, 7000f);
            }, new SoundShape(900f, 4200f), priority: 65, reach: 80f, loop: true, rate: 22050);
            One(all, "loop_skid_loose", SoundBus.Vehicles, 2.4f, -18f, (v, k) =>
            {
                var low = new Svf(420f, 0.7, v.Rate);
                var high = new Svf(3000f, 0.7, v.Rate);
                v.Layer(t =>
                {
                    float n = v.Noise();
                    return low.Low(n) * 1.1f + high.Band(n) * 0.6f;
                }, 0.3f);
                for (int i = 0; i < 420; i++) v.Mode(v.Range(0f, 2.4f), v.Range(900f, 5200f), v.Range(0.1f, 0.5f), 0.008f);
            }, new SoundShape(900f, 5000f), priority: 60, reach: 60f, loop: true, rate: 22050);
            void Roll(string ground, float loud, SoundShape shape, float hum, float humQ, float hiss, float stones) =>
                One(all, "loop_roll_" + ground, SoundBus.Vehicles, 3f, loud, (v, k) =>
                {
                    var a = new Svf(hum, humQ, v.Rate);
                    var b = new Svf(ground == "asphalt" ? 850f : 1300f, 0.7, v.Rate);
                    float sway = 0f;
                    v.Layer(t =>
                    {
                        sway += (v.Noise() - sway) * 0.0008f;
                        float n = v.Noise();
                        return (a.Band(n) * 1.5f + b.Band(n) * hiss) * (1f + 8f * sway);
                    }, 0.4f);
                    for (int i = 0; i < (int)(stones * 3f); i++) v.Mode(v.Range(0f, 3f), v.Range(700f, 5200f), v.Range(0.15f, 0.7f), 0.012f);
                }, shape, priority: 50, reach: 45f, loop: true, rate: 22050);
            Roll("asphalt", -24f, new SoundShape(250f, 3500f), 260f, 0.7f, 0.45f, 0f);
            Roll("gravel", -21f, new SoundShape(700f, 4500f), 210f, 0.7f, 0.5f, 150f);
            Roll("soft", -24f, new SoundShape(120f, 3000f), 150f, 0.6f, 0.2f, 14f);
            Roll("wet", -22f, new SoundShape(900f, 5000f), 300f, 0.6f, 1.6f, 0f);
            One(all, "loop_air", SoundBus.Vehicles, 4f, -23f, (v, k) =>
            {
                var a = new Svf(340f, 0.6, v.Rate);
                var b = new Svf(1500f, 0.9, v.Rate);
                float gust = 0f;
                v.Layer(t =>
                {
                    gust += (v.Noise() - gust) * 0.0005f;
                    float n = v.Noise();
                    return (a.Low(n) * 1.3f + b.Band(n) * 0.28f) * (1f + 10f * gust);
                }, 0.6f);
            }, new SoundShape(200f, 3000f), priority: 45, reach: 20f, loop: true, rate: 22050);
            One(all, "suspension", SoundBus.Vehicles, 0.4f, -21f, (v, k) =>
            {
                v.Thump(0f, 95f, 48f, 0.03f, 0.003f, 0.05f, 1.2f);
                v.Burst(0f, 0.002f, 0.02f, 80f, 900f, 0.9f);
                v.Strike(0.01f, 0.3f, 0.1f, (420f, 1f, 0.07f), (880f, 0.6f, 0.05f), (1700f, 0.4f, 0.03f));
            }, new SoundShape(80f, 1800f, 0.05f), takes: 3, priority: 40, reach: 30f);
            One(all, "car_crash_light", SoundBus.Vehicles, 1f, -13f, (v, k) =>
            {
                v.Thump(0f, 150f, 58f, 0.03f, 0.001f, 0.07f, 1.3f);
                v.Burst(0f, 0.0006f, 0.03f, 250f, 6000f, 1.3f);
                v.Strike(0f, 0.7f, 0.08f, (232f, 1f, 0.24f), (517f, 0.9f, 0.2f), (1090f, 0.6f, 0.14f), (2310f, 0.35f, 0.08f));
                v.Grains(0.05f, 0.7f, 60f, 1400f, 6500f, 0.04f, 0.3f);
            }, new SoundShape(250f, 3600f, 0.05f, 0.03f, 0.5f), takes: 2, priority: 75, reach: 90f);
            One(all, "car_crash_heavy", SoundBus.Vehicles, 2.4f, -9f, (v, k) =>
            {
                // The panels fold (many small collapses), then glass and trim come down.
                v.Thump(0f, 130f, 36f, 0.06f, 0.001f, 0.16f, 2f);
                v.Burst(0f, 0.0005f, 0.05f, 180f, 8000f, 1.8f);
                for (int i = 0; i < 26; i++)
                {
                    float at = v.Range(0f, 0.28f), amp = v.Range(0.3f, 0.9f) * (1f - at * 2.4f);
                    v.Burst(at, 0.0005f, 0.012f, 400f, 6000f, amp);
                    v.Strike(at, amp * 0.6f, 0.3f, (290f, 1f, 0.16f), (710f, 0.8f, 0.12f), (1630f, 0.5f, 0.07f));
                }
                v.Strike(0f, 0.7f, 0.05f, (148f, 1f, 0.6f), (347f, 0.9f, 0.5f), (803f, 0.5f, 0.32f));
                v.Grains(0.12f, 2f, 230f, 2400f, 10500f, 0.08f, 0.38f, 0.32f);
                v.Echoes((0.09f, 0.16f, 1600f), (0.24f, 0.09f, 900f));
                v.Through((t, x) => SynthVoice.Soft(x * 1.4f));
            }, new SoundShape(200f, 4200f, 0.2f, 0.06f, 1.1f), takes: 2, priority: 85, reach: 160f);
        }
    }
}
