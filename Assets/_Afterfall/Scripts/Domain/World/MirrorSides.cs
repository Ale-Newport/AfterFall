using System;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Which of the lights that wet ground mirrors can show in it on which side of the camera. A light's streak runs straight towards the
    /// eye, so a piece of the street only has to ask the few that stand behind it. Two numbers for each side: a bit for each of the first
    /// sixteen lights, and for the next sixteen (AfterfallWetStreaks reads them).
    /// </summary>
    public sealed class MirrorSides
    {
        public const int Sides = 64, Most = 32;

        /// <summary>
        /// A place shows a light whose direction from there is no farther than this from the eye's line through it: the square of the sine,
        /// as in the shader.
        /// </summary>
        public const float Aside = 0.045f;

        /// <summary>The eye moves on before the picture is drawn.</summary>
        private const float Slack = 0.07f;

        public readonly float[] Lights = new float[Sides * 2];

        private int _count;

        public void Clear()
        {
            Array.Clear(Lights, 0, Lights.Length);
            _count = 0;
        }

        /// <summary>The next light, so far from the eye; (alongX, alongZ) is half the length of a front, zero for a point.</summary>
        public void Add(float x, float z, float alongX = 0f, float alongZ = 0f)
        {
            if (_count >= Most) return;
            float bit = 1 << (_count & 15);
            int half = _count >> 4;
            _count++;
            double from = Math.Atan2(z - alongZ, x - alongX), to = Math.Atan2(z + alongZ, x + alongX), way = to - from;
            if (way > Math.PI) way -= 2 * Math.PI;
            if (way < -Math.PI) way += 2 * Math.PI;
            double wide = Math.Asin(Math.Sqrt(Aside)) + Slack, first = Math.Min(from, from + way) - wide, last = Math.Max(from, from + way) + wide;
            bool all = x * x + z * z < 6.25f || last - first >= 2 * Math.PI;
            const double step = 2 * Math.PI / Sides;
            int a = all ? 0 : (int)Math.Floor(first / step), b = all ? Sides - 1 : Math.Min(a + Sides - 1, (int)Math.Floor(last / step));
            for (int s = a; s <= b; s++) Lights[((s % Sides + Sides) % Sides) * 2 + half] += bit;
        }

        /// <summary>The side a place lies on from the eye.</summary>
        public static int Of(float x, float z) => (int)Math.Floor(Math.Atan2(z, x) / (2 * Math.PI) * Sides + Sides) % Sides;

        /// <summary>Whether a side has a light, by the order they were added in.</summary>
        public bool Has(int side, int light) => (((int)Lights[side * 2 + (light >> 4)] >> (light & 15)) & 1) != 0;
    }
}
