using System;
using Afterfall.Core;

namespace Afterfall.Domain.Audio
{
    /// <summary>
    /// One sound being computed: a buffer that layers are added to, with its own random stream and filters, so sounds can be
    /// rendered on any thread and the same name always gives the same samples. A looping sound wraps: whatever rings on past
    /// the end is added to the beginning, so the join is as smooth as the rest.
    /// </summary>
    public sealed partial class SynthVoice
    {
        private const double Tau = 2.0 * Math.PI;
        private readonly DeterministicRandom _rng;

        public SynthVoice(int rate, float seconds, string seed, bool loop = false)
        {
            Rate = rate;
            Loop = loop;
            Samples = new float[Math.Max(1, (int)Math.Round(seconds * rate))];
            _rng = DeterministicRandom.Derive(7081, seed);
        }

        public int Rate { get; }
        public bool Loop { get; }
        public float[] Samples { get; }
        public float Seconds => Samples.Length / (float)Rate;

        // ------------------------------------------------------------------ chance

        public float Noise() => (_rng.NextULong() >> 40) * (2f / (1UL << 24)) - 1f;
        public float Range(float min, float max) => _rng.Range(min, max);
        public int Pick(int count) => _rng.Range(0, count);
        public bool Chance(float p) => _rng.Chance(p);

        // ------------------------------------------------------------------ curves

        /// <summary>Rises in <paramref name="attack"/> seconds, then falls to a third every <paramref name="decay"/> seconds.</summary>
        public static float Decay(float t, float attack, float decay) =>
            t < 0f ? 0f : t < attack ? t / attack : (float)Math.Exp(-(t - attack) / Math.Max(1e-4f, decay));

        /// <summary>0 at both ends of <paramref name="length"/>, 1 in the middle.</summary>
        public static float Bell(float t, float length)
        {
            if (t <= 0f || t >= length) return 0f;
            float s = (float)Math.Sin(Math.PI * t / length);
            return s * s;
        }

        /// <summary>Up over <paramref name="rise"/>, held, down over <paramref name="fall"/> at the end of <paramref name="length"/>.</summary>
        public static float Hold(float t, float length, float rise, float fall)
        {
            if (t <= 0f || t >= length) return 0f;
            return Smooth(Math.Min(1f, t / Math.Max(1e-4f, rise))) * Smooth(Math.Min(1f, (length - t) / Math.Max(1e-4f, fall)));
        }

        public static float Smooth(float k)
        {
            k = k < 0f ? 0f : k > 1f ? 1f : k;
            return k * k * (3f - 2f * k);
        }

        public static float Mix(float a, float b, float k) => a + (b - a) * (k < 0f ? 0f : k > 1f ? 1f : k);

        public static float Soft(float x) => (float)Math.Tanh(x);

        // ------------------------------------------------------------------ layers

        private void Put(int i, float value)
        {
            if (i < 0) return;
            if (i >= Samples.Length)
            {
                if (!Loop) return;
                i %= Samples.Length;
            }
            Samples[i] += value;
        }

        /// <summary>
        /// Adds a continuous layer, one sample at a time in order. In a loop the layer runs on a little and that end is faded
        /// into the beginning: as noise adds up, so there is no dip, or as equal waves do if the layer is <paramref name="periodic"/>
        /// with the loop.
        /// </summary>
        public void Layer(Func<float, float> sample, float loopFade = 0.5f, bool periodic = false)
        {
            int n = Samples.Length;
            if (!Loop)
            {
                for (int i = 0; i < n; i++) Samples[i] += sample(i / (float)Rate);
                return;
            }
            int fade = Math.Min(n / 3, (int)(loopFade * Rate));
            var raw = new float[n + fade];
            for (int i = 0; i < raw.Length; i++) raw[i] = sample(i / (float)Rate);
            for (int i = 0; i < n; i++)
            {
                if (i >= fade)
                {
                    Samples[i] += raw[i];
                    continue;
                }
                double k = (i + 0.5) / fade;
                Samples[i] += (float)(periodic ? raw[i] * k + raw[n + i] * (1.0 - k) : raw[i] * Math.Sin(k * Math.PI * 0.5) + raw[n + i] * Math.Cos(k * Math.PI * 0.5));
            }
        }

        /// <summary>Adds a layer that already repeats exactly with the loop (whole cycles; see <see cref="Whole"/>).</summary>
        public void Exact(Func<float, float> sample)
        {
            for (int i = 0; i < Samples.Length; i++) Samples[i] += sample(i / (float)Rate);
        }

        /// <summary>The frequency nearest <paramref name="hz"/> that fits a whole number of times into the loop.</summary>
        public float Whole(float hz) => (float)(Math.Max(1.0, Math.Round(hz * (double)Seconds)) / Seconds);

        /// <summary>A struck resonance: a tone at <paramref name="hz"/> that has faded by 60 dB after <paramref name="ring"/> seconds.</summary>
        public void Mode(float at, float hz, float amp, float ring, float attack = 0f)
        {
            if (hz >= Rate * 0.47f) return;
            int start = (int)(at * Rate), count = Math.Min((int)(ring * 1.15f * Rate) + 1, Loop ? Samples.Length : Samples.Length - start);
            double w = Tau * hz / Rate, r = Math.Exp(-6.9078 / Math.Max(1.0, ring * Rate));
            double c = 2.0 * r * Math.Cos(w), d = r * r, y1 = 0.0, y2 = -Math.Sin(w) / r;
            int rise = (int)(attack * Rate);
            for (int i = 0; i < count; i++)
            {
                double y = c * y1 - d * y2;
                y2 = y1;
                y1 = y;
                Put(start + i, (float)(amp * y) * (i < rise ? i / (float)rise : 1f));
            }
        }

        /// <summary>Several resonances struck together, each a little off its pitch so no two strikes are the same.</summary>
        public void Strike(float at, float amp, float spread, params (float Hz, float Amp, float Ring)[] modes)
        {
            foreach ((float hz, float a, float ring) in modes)
                Mode(at, hz * (1f + Range(-spread, spread)), amp * a * Range(0.8f, 1.15f), ring * Range(0.85f, 1.15f));
        }

        /// <summary>A burst of noise between two frequencies. It is as strong as a tone of the same amplitude, however narrow the band is.</summary>
        public void Burst(float at, float attack, float decay, float low, float high, float amp)
        {
            int start = (int)(at * Rate), count = (int)((attack + decay * 7f) * Rate);
            if (!Loop) count = Math.Min(count, Samples.Length - start);
            var lp = new Svf(high, 0.7, Rate);
            var hp = new Svf(Math.Max(10f, low), 0.7, Rate);
            bool cut = low > 15f;
            amp *= 1.225f / (float)Math.Sqrt(Math.Max(0.004f, (Math.Min(high, Rate * 0.5f) - low) / (Rate * 0.5f)));
            for (int i = 0; i < count; i++)
            {
                float x = lp.Low(Noise());
                if (cut) x = hp.High(x);
                Put(start + i, x * amp * Decay(i / (float)Rate, attack, decay));
            }
        }

        /// <summary>A thump: a tone falling from one pitch to another.</summary>
        public void Thump(float at, float from, float to, float glide, float attack, float decay, float amp)
        {
            int start = (int)(at * Rate), count = (int)((attack + decay * 7f) * Rate);
            if (!Loop) count = Math.Min(count, Samples.Length - start);
            double phase = 0.0;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                phase += Tau * (to + (from - to) * Math.Exp(-t / Math.Max(1e-4, glide))) / Rate;
                Put(start + i, (float)Math.Sin(phase) * amp * Decay(t, attack, decay));
            }
        }

        /// <summary>Loose grains (gravel, splinters, glass): many tiny strikes, <paramref name="perSecond"/> at first and fewer as it settles.</summary>
        public void Grains(float at, float seconds, float perSecond, float low, float high, float ring, float amp, float settle = 0.4f)
        {
            float t = 0f;
            while (true)
            {
                float left = (float)Math.Exp(-t / Math.Max(0.01f, seconds * settle));
                t += -(float)Math.Log(Math.Max(1e-6f, Range(0f, 1f))) / Math.Max(1f, perSecond * left);
                if (t >= seconds) return;
                float hz = low * (float)Math.Pow(high / low, Range(0f, 1f));
                Mode(at + t, hz, amp * left * Range(0.25f, 1f), ring * Range(0.5f, 1.4f));
            }
        }

        /// <summary>A plucked string (Karplus-Strong); <paramref name="damping"/> 0 is bright, 1 dull.</summary>
        public void Pluck(float at, float hz, float amp, float ring, float damping)
        {
            int start = (int)(at * Rate), count = (int)(ring * 1.3f * Rate);
            if (!Loop) count = Math.Min(count, Samples.Length - start);
            // The line's length is a whole number of samples; an all-pass makes up the rest, or high notes are out of tune.
            double period = Rate / (double)hz - 0.5;
            int length = Math.Max(2, (int)Math.Floor(period - 0.1));
            double frac = period - length, ap = (1.0 - frac) / (1.0 + frac);
            var line = new double[length];
            double mean = 0.0, soft = 0.0;
            for (int i = 0; i < length; i++)
            {
                soft += (Noise() - soft) * (1.0 - 0.75 * damping);
                line[i] = soft;
                mean += soft / length;
            }
            for (int i = 0; i < length; i++) line[i] -= mean;
            double loss = Math.Pow(0.001, 1.0 / Math.Max(1.0, ring * hz)), last = 0.0, apIn = 0.0, apOut = 0.0;
            int k = 0;
            for (int i = 0; i < count; i++)
            {
                double x = line[k];
                double y = loss * 0.5 * (x + last);
                last = x;
                double z = ap * y + apIn - ap * apOut;
                apIn = y;
                apOut = z;
                line[k] = z;
                k = k + 1 == length ? 0 : k + 1;
                Put(start + i, (float)(x * amp) * Math.Min(1f, (count - i) / (0.02f * Rate)));
            }
        }

        /// <summary>A two-operator FM note, as an electric piano or a bell.</summary>
        public void Fm(float at, float hz, float ratio, float index, float indexDecay, float attack, float decay, float amp)
        {
            int start = (int)(at * Rate), count = (int)((attack + decay * 7f) * Rate);
            if (!Loop) count = Math.Min(count, Samples.Length - start);
            for (int i = 0; i < count; i++)
            {
                double t = i / (double)Rate;
                double m = Math.Sin(Tau * hz * ratio * t) * index * Math.Exp(-t / indexDecay);
                Put(start + i, (float)Math.Sin(Tau * hz * t + m) * amp * Decay((float)t, attack, decay));
            }
        }

        // ------------------------------------------------------------------ oscillators (integrated phase)

        /// <summary>A saw without the harsh fold-over of a naive one. <paramref name="phase"/> is kept by the caller, 0..1.</summary>
        public float Saw(ref double phase, float hz)
        {
            double step = Math.Abs(hz) / Rate;
            phase += step;
            if (phase >= 1.0) phase -= Math.Floor(phase);
            return (float)(2.0 * phase - 1.0 - Blep(phase, step));
        }

        public float Square(ref double phase, float hz, double width = 0.5)
        {
            double step = Math.Abs(hz) / Rate;
            phase += step;
            if (phase >= 1.0) phase -= Math.Floor(phase);
            double other = phase + 1.0 - width;
            other -= Math.Floor(other);
            return (float)((phase < width ? 1.0 : -1.0) + Blep(phase, step) - Blep(other, step));
        }

        public float Sine(ref double phase, float hz)
        {
            phase += hz / (double)Rate;
            if (phase >= 1.0) phase -= Math.Floor(phase);
            return (float)Math.Sin(Tau * phase);
        }

        private static double Blep(double t, double step)
        {
            if (step <= 0.0) return 0.0;
            if (t < step)
            {
                t /= step;
                return t + t - t * t - 1.0;
            }
            if (t > 1.0 - step)
            {
                t = (t - 1.0) / step;
                return t * t + t + t + 1.0;
            }
            return 0.0;
        }

        // ------------------------------------------------------------------ finishing

        /// <summary>Runs everything so far through <paramref name="shape"/> (saturation, a small speaker, a gate).</summary>
        public void Through(Func<float, float, float> shape)
        {
            for (int i = 0; i < Samples.Length; i++) Samples[i] = shape(i / (float)Rate, Samples[i]);
        }

        /// <summary>Filters everything so far between two frequencies; a loop is run round twice so its join stays smooth.</summary>
        public void Pass(float low, float high)
        {
            var lp = new Svf(high, 0.7, Rate);
            var hp = new Svf(low, 0.7, Rate);
            for (int round = Loop ? 0 : 1; round < 2; round++)
                for (int i = 0; i < Samples.Length; i++)
                {
                    float x = Samples[i];
                    if (high > 0f) x = lp.Low(x);
                    if (low > 0f) x = hp.High(x);
                    if (round == 1) Samples[i] = x;
                }
        }

        /// <summary>Echoes of everything so far off things around: (seconds, share, dullness in Hz).</summary>
        public void Echoes(params (float After, float Share, float Hz)[] echoes)
        {
            var dry = (float[])Samples.Clone();
            foreach ((float after, float share, float hz) in echoes)
            {
                var lp = new Svf(hz, 0.7, Rate);
                int late = (int)(after * Rate);
                for (int i = 0; i < dry.Length; i++) Put(i + late, lp.Low(dry[i]) * share);
            }
        }

        /// <summary>A short room or outdoor tail: four combs and two all-passes (Schroeder), mixed in at <paramref name="share"/>.</summary>
        public void Tail(float seconds, float share, float hz)
        {
            int n = Samples.Length;
            var wet = new float[n];
            int[] combs = { (int)(0.0297f * Rate), (int)(0.0371f * Rate), (int)(0.0411f * Rate), (int)(0.0437f * Rate) };
            foreach (int length in combs)
            {
                var line = new float[length];
                float back = (float)Math.Pow(0.001, length / (seconds * Rate)), held = 0f, a = 1f - (float)Math.Exp(-Tau * hz / Rate);
                int k = 0;
                for (int round = Loop ? 0 : 1; round < 2; round++)
                    for (int i = 0; i < n; i++)
                    {
                        float x = line[k];
                        held += a * (x - held);
                        line[k] = Samples[i] + held * back;
                        k = k + 1 == length ? 0 : k + 1;
                        if (round == 1) wet[i] += x * 0.25f;
                    }
            }
            foreach (int length in new[] { (int)(0.005f * Rate), (int)(0.0017f * Rate) })
            {
                var line = new float[Math.Max(1, length)];
                int k = 0;
                for (int i = 0; i < n; i++)
                {
                    float old = line[k], x = wet[i];
                    float y = -0.7f * x + old;
                    line[k] = x + 0.7f * y;
                    k = k + 1 == line.Length ? 0 : k + 1;
                    wet[i] = y;
                }
            }
            for (int i = 0; i < n; i++) Samples[i] += wet[i] * share;
        }
    }
}
