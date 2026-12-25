using System;

namespace Afterfall.Domain.Audio
{
    /// <summary>
    /// A state-variable filter that stays stable while its pitch is moved: low, band and high pass of one input. Each sound
    /// under construction has its own, so any number can be computed at once.
    /// </summary>
    public struct Svf
    {
        private double _a, _b, _hz, _q, _a1, _a2, _a3, _k;

        public Svf(double hz, double q, int rate) : this()
        {
            Tune(hz, q, rate);
        }

        /// <summary>Moves the filter to <paramref name="hz"/>; <paramref name="q"/> 0.7 is flat, higher rings.</summary>
        public void Tune(double hz, double q, int rate)
        {
            if (hz == _hz && q == _q) return;
            _hz = hz;
            _q = q;
            double g = Math.Tan(Math.PI * Math.Max(5.0, Math.Min(hz, rate * 0.47)) / rate);
            _k = 1.0 / Math.Max(0.05, q);
            _a1 = 1.0 / (1.0 + g * (g + _k));
            _a2 = g * _a1;
            _a3 = g * _a2;
        }

        private void Step(double x, out double low, out double band)
        {
            double v3 = x - _b, v1 = _a1 * _a + _a2 * v3, v2 = _b + _a2 * _a + _a3 * v3;
            _a = 2.0 * v1 - _a;
            _b = 2.0 * v2 - _b;
            low = v2;
            band = v1;
        }

        public float Low(double x)
        {
            Step(x, out double low, out _);
            return (float)low;
        }

        /// <summary>Band pass with a gain of 1 at its centre.</summary>
        public float Band(double x)
        {
            Step(x, out _, out double band);
            return (float)(band * _k);
        }

        public float High(double x)
        {
            Step(x, out double low, out double band);
            return (float)(x - _k * band - low);
        }
    }
}
