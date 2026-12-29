using System;
using System.Numerics;

namespace Afterfall.Tests.EditMode
{
    /// <summary>
    /// What a linear light becomes in the finished picture: the pipeline's grading (exposure, white balance, contrast, split toning,
    /// lift, saturation) and its ACES film curve, worked out on the processor. Checked against measured pixels of the game's pictures.
    /// </summary>
    internal static class PictureModel
    {
        /// <summary>The settings of a clear noon and of a clear night in a lit street, as the day's cycle has them.</summary>
        internal static readonly (float Exposure, float Contrast, float Saturation, float Temperature, float Lift) Noon = (0.35f, 7f, -5f, 4f, 0f),
            Street = (0.8f, 4f, -16f, -8f, 0.2f), Alley = (1.1f, 4f, -28f, -16f, 0.2f);

        /// <summary>The colour on the screen, 0 to 255 each.</summary>
        internal static Vector3 Shown(double r, double g, double b, (float Exposure, float Contrast, float Saturation, float Temperature, float Lift) look)
        {
            double bright = Math.Pow(2, look.Exposure);
            double[] lms = Times(ToLms, new[] { r * bright, g * bright, b * bright }), balance = Balance(look.Temperature);
            for (int i = 0; i < 3; i++) lms[i] *= balance[i];
            double[] c = Times(SrgbToAp0, Times(FromLms, lms));
            for (int i = 0; i < 3; i++) c[i] = FromLog((ToLog(c[i]) - 0.4135884) * (1 + look.Contrast / 100) + 0.4135884);
            c = Positive(Times(Ap0ToAp1, c));
            // Split toning: cool shadows, warm highlights.
            var gamma = new double[3];
            for (int i = 0; i < 3; i++) gamma[i] = Math.Pow(c[i], 1 / 2.2);
            double l = Clamp(0.2126729 * Clamp(gamma[0]) + 0.7151522 * Clamp(gamma[1]) + 0.0721750 * Clamp(gamma[2]));
            for (int i = 0; i < 3; i++)
            {
                double v = Soft(gamma[i], 0.5 + (Shadows[i] - 0.5) * (1 - l));
                v = Soft(Math.Max(v, 0), 0.5 + (Highlights[i] - 0.5) * l);
                c[i] = Math.Pow(Math.Pow(Math.Max(v, 0), 2.2), 1 / (1 + look.Lift));
            }
            double grey = 0.2126729 * c[0] + 0.7151522 * c[1] + 0.0721750 * c[2];
            for (int i = 0; i < 3; i++) c[i] = Math.Max(0, grey + (1 + look.Saturation / 100) * (c[i] - grey));
            double[] s = Film(Times(Ap1ToAp0, c));
            float Screen(double x)
            {
                x = Clamp(x);
                return (float)(255 * (x <= 0.0031308 ? 12.92 * x : 1.055 * Math.Pow(x, 1 / 2.4) - 0.055));
            }
            return new Vector3(Screen(s[0]), Screen(s[1]), Screen(s[2]));
        }

        // ------------------------------------------------------------------ the film curve

        private static double[] Film(double[] aces)
        {
            double most = Math.Max(aces[0], Math.Max(aces[1], aces[2])), least = Math.Min(aces[0], Math.Min(aces[1], aces[2]));
            double full = (Math.Max(most, 1e-4) - Math.Max(least, 1e-4)) / Math.Max(most, 1e-2), r = aces[0], g = aces[1], b = aces[2];
            // The glow.
            double yc = (b + g + r + 1.75 * Math.Sqrt(Math.Max(b * (b - g) + g * (g - r) + r * (r - b), 0))) / 3;
            double x = (full - 0.4) / 0.2, t = Math.Max(1 - Math.Abs(x / 2), 0), gain = 0.05 * (1 + Math.Sign(x) * (1 - t * t)) / 2;
            double glow = 1 + (yc <= 0.16 / 3 ? gain : yc >= 0.16 ? 0 : gain * (0.08 / yc - 0.5));
            r *= glow;
            g *= glow;
            b *= glow;
            // The red modifier.
            double hue = r == g && g == b ? 0 : Math.Atan2(Math.Sqrt(3) * (g - b), 2 * r - g - b) * 180 / Math.PI, w = Clamp(1 - Math.Abs(2 * hue / 135));
            w = w * w * (3 - 2 * w);
            r += w * w * full * (0.03 - r) * (1 - 0.82);
            double[] c = Positive(Times(Ap0ToAp1, new[] { r, g, b }));
            double y = Dot(Ap1Y, c);
            for (int i = 0; i < 3; i++)
            {
                double v = y + (c[i] - y) * 0.96;
                c[i] = v * (278.5085 * v + 10.7772) / (v * (293.6045 * v + 88.7122) + 80.6889);
            }
            // The dim surround.
            double[] xyz = Times(Ap1ToXyz, c);
            double sum = xyz[0] + xyz[1] + xyz[2];
            if (sum > 0 && xyz[1] > 0)
            {
                double u = xyz[0] / sum, v = xyz[1] / sum, up = Math.Pow(xyz[1], 0.9811);
                c = Times(XyzToAp1, new[] { u * up / v, up, (1 - u - v) * up / v });
            }
            y = Dot(Ap1Y, c);
            for (int i = 0; i < 3; i++) c[i] = y + (c[i] - y) * 0.93;
            return Times(XyzToSrgb, Times(D60ToD65, Times(Ap1ToXyz, c)));
        }

        private static double[] Balance(double temperature, double tint = 2)
        {
            double t = temperature / 65, green = tint / 65, x = 0.31271 - t * (t < 0 ? 0.1 : 0.05), y = 2.87 * x - 3 * x * x - 0.27509507 + green * 0.05;
            double u = x / y, v = (1 - x - y) / y;
            return new[] { 0.949237 / (0.7328 * u + 0.4296 - 0.1624 * v), 1.03542 / (-0.7036 * u + 1.6975 + 0.0061 * v), 1.08728 / (0.0030 * u + 0.0136 + 0.9834 * v) };
        }

        private static double ToLog(double a) => a <= 0 ? -0.3584474886 : a < 1 / 32768.0 ? (Math.Log(1 / 65536.0 + a * 0.5, 2) + 9.72) / 17.52 : (Math.Log(a, 2) + 9.72) / 17.52;

        private static double FromLog(double c) => c < -0.3013698630 ? (Math.Pow(2, c * 17.52 - 9.72) - 1 / 65536.0) * 2 : Math.Pow(2, c * 17.52 - 9.72);

        private static double Soft(double b, double with) => with >= 0.5 ? Math.Sqrt(b) * (2 * with - 1) + 2 * b * (1 - with) : 2 * b * with + b * b * (1 - 2 * with);

        private static double Clamp(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        private static double[] Positive(double[] v) => new[] { Math.Max(0, v[0]), Math.Max(0, v[1]), Math.Max(0, v[2]) };

        private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

        private static double[] Times(double[,] m, double[] v) => new[]
        {
            m[0, 0] * v[0] + m[0, 1] * v[1] + m[0, 2] * v[2], m[1, 0] * v[0] + m[1, 1] * v[1] + m[1, 2] * v[2], m[2, 0] * v[0] + m[2, 1] * v[1] + m[2, 2] * v[2]
        };

        private static double[,] Inverse(double[,] m)
        {
            var n = new double[3, 3];
            double det = 0;
            for (int i = 0; i < 3; i++) det += m[0, i] * (m[1, (i + 1) % 3] * m[2, (i + 2) % 3] - m[1, (i + 2) % 3] * m[2, (i + 1) % 3]);
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    n[j, i] = (m[(i + 1) % 3, (j + 1) % 3] * m[(i + 2) % 3, (j + 2) % 3] - m[(i + 1) % 3, (j + 2) % 3] * m[(i + 2) % 3, (j + 1) % 3]) / det;
            return n;
        }

        private static readonly double[] Ap1Y = { 0.2722287168, 0.6740817658, 0.0536895174 }, Shadows = { 0.48, 0.5, 0.52 }, Highlights = { 0.58, 0.52, 0.45 };

        private static readonly double[,] SrgbToAp0 = { { 0.4397010, 0.3829780, 0.1773350 }, { 0.0897923, 0.8134230, 0.0967616 }, { 0.0175440, 0.1115440, 0.8707040 } },
            Ap0ToAp1 = { { 1.4514393161, -0.2365107469, -0.2149285693 }, { -0.0765537734, 1.1762296998, -0.0996759264 }, { 0.0083161484, -0.0060324498, 0.9977163014 } },
            Ap1ToXyz = { { 0.6624541811, 0.1340042065, 0.1561876870 }, { 0.2722287168, 0.6740817658, 0.0536895174 }, { -0.0055746495, 0.0040607335, 1.0103391003 } },
            XyzToSrgb = { { 3.2409699419, -1.5373831776, -0.4986107603 }, { -0.9692436363, 1.8759675015, 0.0415550574 }, { 0.0556300797, -0.2039769589, 1.0569715142 } },
            D60ToD65 = { { 0.98722400, -0.00611327, 0.0159533 }, { -0.00759836, 1.00186000, 0.0053302 }, { 0.00307257, -0.00509595, 1.0816800 } },
            ToLms = { { 3.90405e-1, 5.49941e-1, 8.92632e-3 }, { 7.08416e-2, 9.63172e-1, 1.35775e-3 }, { 2.31082e-2, 1.28021e-1, 9.36245e-1 } },
            FromLms = Inverse(ToLms), Ap1ToAp0 = Inverse(Ap0ToAp1), XyzToAp1 = Inverse(Ap1ToXyz);
    }
}
