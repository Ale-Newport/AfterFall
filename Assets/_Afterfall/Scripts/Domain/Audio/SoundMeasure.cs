using System;

namespace Afterfall.Domain.Audio
{
    /// <summary>
    /// What can be said about a sound without listening to it: how loud it is to the ear, where its energy lies, how fast it
    /// comes and goes, and whether it has faults (clipping, an offset, a click at the join of a loop).
    /// </summary>
    public sealed class SoundMeasure
    {
        public float Seconds { get; private set; }
        public float Peak { get; private set; }

        /// <summary>The average of the samples: anything but 0 clicks when the sound starts and stops.</summary>
        public float Offset { get; private set; }

        /// <summary>The loudest 0.4 s in LUFS (ITU-R BS.1770, so weighted as the ear hears).</summary>
        public float Loudness { get; private set; }

        /// <summary>
        /// The middle of the spectrum's energy as the ear weighs it (A-weighting): how bright it sounds (Hz). A thump the ear
        /// hardly hears does not pull it down, and faint hiss does not pull it up.
        /// </summary>
        public float Centroid { get; private set; }

        /// <summary>The frequency below which 85 % of the energy lies (Hz).</summary>
        public float Rolloff { get; private set; }

        /// <summary>Seconds from the first audible sample to the loudest moment.</summary>
        public float Attack { get; private set; }

        /// <summary>Seconds from the loudest moment until it has fallen by 20 dB (the whole rest if it never does).</summary>
        public float Fall { get; private set; }

        /// <summary>1 like white noise, near 0 like a tone.</summary>
        public float Flatness { get; private set; }

        /// <summary>The step from the last sample to the first against the largest steps within the sound: over 1 the join is heard.</summary>
        public float Seam { get; private set; }

        /// <summary>Not a number, or infinite, somewhere.</summary>
        public bool Broken { get; private set; }

        /// <summary>Share of the samples at full scale.</summary>
        public float Clipped { get; private set; }

        public static SoundMeasure Of(SoundBuffer sound)
        {
            float[] x = sound.Mono();
            var m = new SoundMeasure { Seconds = sound.Seconds };
            double sum = 0.0;
            int full = 0;
            foreach (float s in sound.Samples)
            {
                if (float.IsNaN(s) || float.IsInfinity(s)) m.Broken = true;
                float a = Math.Abs(s);
                if (a > m.Peak) m.Peak = a;
                if (a >= 0.999f) full++;
            }
            if (m.Broken || x.Length < 2) return m;
            m.Clipped = full / (float)sound.Samples.Length;
            var steps = new float[x.Length - 1];
            for (int i = 0; i < x.Length; i++)
            {
                sum += x[i];
                if (i > 0) steps[i - 1] = Math.Abs(x[i] - x[i - 1]);
            }
            m.Offset = (float)(sum / x.Length);
            Array.Sort(steps);
            m.Seam = Math.Abs(x[0] - x[x.Length - 1]) / Math.Max(1e-9f, steps[(int)(steps.Length * 0.998f)]);
            m.Loudness = Lufs(sound);
            Envelope(m, x, sound.Rate);
            Spectrum(m, x, sound.Rate);
            return m;
        }

        // ------------------------------------------------------------------ loudness

        /// <summary>The loudest 0.4 s of a sound in LUFS; a shorter one is measured as if silence followed.</summary>
        public static float Lufs(SoundBuffer sound)
        {
            int n = sound.Frames, window = (int)(0.4f * sound.Rate);
            var power = new double[n];
            for (int c = 0; c < sound.Channels; c++)
            {
                var shelf = Shelf(sound.Rate);
                var pass = HighPass(sound.Rate);
                for (int i = 0; i < n; i++)
                {
                    double y = pass.Run(shelf.Run(sound.Samples[i * sound.Channels + c]));
                    power[i] += y * y;
                }
            }
            // A mono clip comes out of both speakers.
            double scale = sound.Channels == 1 ? 2.0 : 1.0, run = 0.0, best = 0.0;
            for (int i = 0; i < n; i++)
            {
                run += power[i];
                if (i >= window) run -= power[i - window];
                if (run > best) best = run;
            }
            return best <= 0.0 ? -120f : (float)(-0.691 + 10.0 * Math.Log10(Math.Max(1e-12, best * scale / window)));
        }

        private struct Biquad
        {
            public double B0, B1, B2, A1, A2;
            private double _x1, _x2, _y1, _y2;

            public double Run(double x)
            {
                double y = B0 * x + B1 * _x1 + B2 * _x2 - A1 * _y1 - A2 * _y2;
                _x2 = _x1;
                _x1 = x;
                _y2 = _y1;
                _y1 = y;
                return y;
            }
        }

        // The two filters of the standard, worked out for any sample rate.
        private static Biquad Shelf(int rate)
        {
            const double f0 = 1681.974450955533, gain = 3.999843853973347, q = 0.7071752369554196;
            double k = Math.Tan(Math.PI * f0 / rate), vh = Math.Pow(10.0, gain / 20.0), vb = Math.Pow(vh, 0.4996667741545416), a0 = 1.0 + k / q + k * k;
            return new Biquad
            {
                B0 = (vh + vb * k / q + k * k) / a0, B1 = 2.0 * (k * k - vh) / a0, B2 = (vh - vb * k / q + k * k) / a0,
                A1 = 2.0 * (k * k - 1.0) / a0, A2 = (1.0 - k / q + k * k) / a0
            };
        }

        private static Biquad HighPass(int rate)
        {
            const double f0 = 38.13547087602444, q = 0.5003270373238773;
            double k = Math.Tan(Math.PI * f0 / rate), a0 = 1.0 + k / q + k * k;
            return new Biquad { B0 = 1.0, B1 = -2.0, B2 = 1.0, A1 = 2.0 * (k * k - 1.0) / a0, A2 = (1.0 - k / q + k * k) / a0 };
        }

        // ------------------------------------------------------------------ envelope

        private static void Envelope(SoundMeasure m, float[] x, int rate)
        {
            // Energy in steps of 2 ms, smoothed over 6 ms.
            int step = Math.Max(1, rate / 500), n = x.Length / step;
            if (n < 3) return;
            var raw = new double[n];
            for (int k = 0; k < n; k++)
                for (int i = 0; i < step; i++) raw[k] += x[k * step + i] * x[k * step + i];
            var e = new double[n];
            for (int k = 0; k < n; k++) e[k] = (raw[Math.Max(0, k - 1)] + raw[k] + raw[Math.Min(n - 1, k + 1)]) / 3.0;
            int top = 0;
            for (int k = 1; k < n; k++)
                if (e[k] > e[top]) top = k;
            int first = 0;
            while (first < top && e[first] < e[top] * 0.01) first++;
            int last = top;
            for (int k = top; k < n; k++)
                if (e[k] > e[top] * 0.01) last = k;
            m.Attack = (top - first) * step / (float)rate;
            m.Fall = (last - top) * step / (float)rate;
        }

        // ------------------------------------------------------------------ spectrum

        /// <summary>The average power spectrum in <paramref name="size"/>/2 bins, over the whole sound.</summary>
        public static double[] PowerSpectrum(float[] x, int size = 4096)
        {
            var bins = new double[size / 2];
            var re = new double[size];
            var im = new double[size];
            int hop = size / 2, frames = Math.Max(1, (x.Length - size + hop) / hop + 1);
            for (int f = 0; f < frames; f++)
            {
                for (int i = 0; i < size; i++)
                {
                    int at = f * hop + i;
                    double w = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / size);
                    re[i] = at < x.Length ? x[at] * (x.Length < size ? 1.0 : w) : 0.0;
                    im[i] = 0.0;
                }
                Fft(re, im);
                for (int i = 0; i < bins.Length; i++) bins[i] += re[i] * re[i] + im[i] * im[i];
            }
            return bins;
        }

        /// <summary>The share of a sound's energy between two frequencies.</summary>
        public static float Share(SoundBuffer sound, float low, float high)
        {
            double[] p = PowerSpectrum(sound.Mono());
            double hz = sound.Rate * 0.5 / p.Length, all = 0.0, inside = 0.0;
            for (int i = 1; i < p.Length; i++)
            {
                all += p[i];
                if (i * hz >= low && i * hz < high) inside += p[i];
            }
            return all <= 0.0 ? 0f : (float)(inside / all);
        }

        private static void Spectrum(SoundMeasure m, float[] x, int rate)
        {
            double[] p = PowerSpectrum(x);
            double hz = rate * 0.5 / p.Length, sum = 0.0, weighted = 0.0, energy = 0.0, logs = 0.0;
            int counted = 0;
            for (int i = 1; i < p.Length; i++)
            {
                double heard = p[i] * Ear(i * hz);
                sum += heard;
                weighted += heard * i * hz;
                energy += p[i];
                logs += Math.Log(p[i] + 1e-20);
                counted++;
            }
            if (sum <= 0.0) return;
            m.Centroid = (float)(weighted / sum);
            m.Flatness = (float)(Math.Exp(logs / counted) / (energy / counted));
            double run = 0.0;
            for (int i = 1; i < p.Length; i++)
            {
                run += p[i];
                if (run < energy * 0.85) continue;
                m.Rolloff = (float)(i * hz);
                break;
            }
        }

        /// <summary>What the ear makes of a tone's energy at a frequency (the A curve, squared).</summary>
        private static double Ear(double hz)
        {
            double f = hz * hz, a = 148693636.0 * f * f / ((f + 424.36) * Math.Sqrt((f + 11599.29) * (f + 544496.41)) * (f + 148693636.0));
            return a * a;
        }

        private static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i >= j) continue;
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double angle = -2.0 * Math.PI / len, wr = Math.Cos(angle), wi = Math.Sin(angle);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1.0, ci = 0.0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = a + len / 2;
                        double tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr;
                        im[b] = im[a] - ti;
                        re[a] += tr;
                        im[a] += ti;
                        double next = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = next;
                    }
                }
            }
        }
    }
}
