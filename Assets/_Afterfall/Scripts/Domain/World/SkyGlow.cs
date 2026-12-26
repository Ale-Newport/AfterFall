using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>A part of a city as the sky over it sees it.</summary>
    public struct GlowSource
    {
        /// <summary>Square metres of floors on a chunk that make an <see cref="Amount"/> of 1.</summary>
        public const double FullFloors = 45000;

        public float X, Z, Amount;
    }

    /// <summary>
    /// The light a city sends up at night and the air sends back, by the side one looks to: a dome over the skyline from outside, all of
    /// the sky from within. It follows the parts of the city that still have power, and the weather: clouds, haze and rain throw more of it
    /// back. Only the picture uses it. The simulation's darkness knows nothing of it.
    /// </summary>
    public sealed class SkyGlow
    {
        /// <summary>Sides of the sky the glow is kept for. Side 0 begins at +X and they go round towards +Z.</summary>
        public const int Sides = 32;

        /// <summary>From this far off the glow of a place stands half over the land and half over one's head, in metres.</summary>
        private const float Above = 800f;

        /// <summary>How far a place's light carries through clear air until a third is left, in metres.</summary>
        private const float Carries = 5200f;

        /// <summary>Close to the land, as from a town beyond the hill, and high up, as from the streets around: per side, 0 to about 1.</summary>
        public readonly float[] Low = new float[Sides], High = new float[Sides];

        private static readonly float[] Cos = new float[Sides], Sin = new float[Sides];

        static SkyGlow()
        {
            for (int i = 0; i < Sides; i++)
            {
                double a = (i + 0.5) * 2 * Math.PI / Sides;
                Cos[i] = (float)Math.Cos(a);
                Sin[i] = (float)Math.Sin(a);
            }
        }

        /// <summary>The glow over one's own head: the mean of <see cref="High"/>.</summary>
        public float Overhead
        {
            get
            {
                float sum = 0f;
                foreach (float v in High) sum += v;
                return sum / Sides;
            }
        }

        /// <summary>How much more of the light comes back from clouds, haze and rain than from a clear sky.</summary>
        public static float Weather(float cloud, float rain, float storm) => 1f + 1.7f * Clamp(cloud) + 0.4f * Clamp(rain) + 0.2f * Clamp(storm);

        private float _x, _z, _thrown, _thick;

        /// <summary>
        /// The glow around a place in the world. <paramref name="power"/> is the mains of each source, 0 to 1. A place far away grows
        /// weaker with the distance, and in a downpour the air between hides it.
        /// </summary>
        public void Look(List<GlowSource> sources, float[] power, float x, float z, float cloud, float rain, float storm)
        {
            Begin(x, z, cloud, rain, storm);
            for (int s = 0; s < sources.Count; s++) Add(sources[s], power[s]);
            Finish();
        }

        /// <summary>The same in steps, for a caller who spreads it over some frames: <see cref="Add"/> every source, then <see cref="Finish"/>.</summary>
        public void Begin(float x, float z, float cloud, float rain, float storm)
        {
            Array.Clear(Low, 0, Sides);
            Array.Clear(High, 0, Sides);
            _x = x;
            _z = z;
            _thrown = Weather(cloud, rain, storm);
            _thick = 1f / Carries + 0.00022f * Clamp(rain) + 0.0001f * Clamp(storm);
        }

        public void Add(in GlowSource source, float power)
        {
            float amount = source.Amount * Clamp(power), dx = source.X - _x, dz = source.Z - _z, d = (float)Math.Sqrt(dx * dx + dz * dz);
            float light = amount * _thrown * (float)Math.Exp(-d * _thick) / (1f + d * d / (1900f * 1900f));
            if (light < 0.0005f) return;
            float over = 1f / (1f + d * d / (Above * Above));
            // Right among it the light comes from all sides, from far off from one.
            float narrow = 1.2f + 22f * d * d / (d * d + 2400f * 2400f), ux = d > 1f ? dx / d : 0f, uz = d > 1f ? dz / d : 0f;
            for (int i = 0; i < Sides; i++)
            {
                float towards = (float)Math.Pow(Math.Max(0f, 0.5f + 0.5f * (ux * Cos[i] + uz * Sin[i])), narrow);
                High[i] += light * over * (over + (1f - over) * towards);
                Low[i] += light * (1f - over) * towards;
            }
        }

        public void Finish()
        {
            for (int i = 0; i < Sides; i++)
            {
                High[i] = Soft(High[i] * Whole);
                Low[i] = Soft(Low[i] * Whole);
            }
        }

        /// <summary>The share of all of the light that still shines.</summary>
        public static float Share(List<GlowSource> sources, float[] power)
        {
            float all = 0f, on = 0f;
            for (int s = 0; s < sources.Count; s++)
            {
                all += sources[s].Amount;
                on += sources[s].Amount * Clamp(power[s]);
            }
            return all > 0f ? on / all : 0f;
        }

        // Scales the sum so that the middle of the city on a clear night comes to about two thirds.
        private const float Whole = 0.13f;

        // Twice as many lamps do not make the sky twice as bright to the eye.
        private static float Soft(float v) => v / (1f + 0.45f * v);

        private static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
