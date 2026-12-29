using System;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The beam of a headlight. A spotlight has the same strength in all directions, so with enough of it for the road at
    /// twenty meters the ground before the bumper would burn out to white. A real lamp gives the near ground only a little of
    /// its light, and so does this one: a picture before the light (a light cookie) takes back what points steeply down, so
    /// that the road is about evenly lit from the bumper to where the beam is let go in full.
    /// </summary>
    public static class CarBeam
    {
        /// <summary>The cone of the spotlight, the part of it in full strength, and how far it is dipped (degrees).</summary>
        public const float Angle = 56f, Inner = 12f, Dip = 3f;

        /// <summary>As far as the light reaches, and how far above the lens it sits (meters).</summary>
        public const float Range = 80f, Raise = 0.35f;

        /// <summary>The strength of each of a car's two lamps, and of a quad bike's only one.</summary>
        public const float Strength = 600f, QuadStrength = 1000f;

        /// <summary>The same light for a car of the traffic: one lamp stands for both and reaches less far, since a few of them share a street.</summary>
        public const float TrafficStrength = 700f, TrafficRange = 45f;

        /// <summary>From here on up all of the light goes out (degrees below the horizon; ten and a half meters ahead of a lamp one meter up).</summary>
        public const float Full = 5.5f;

        /// <summary>The cookie's edge in pixels.</summary>
        public const int Size = 128;

        // The light on the ground falls with the cube of this sine. A little less than that is taken back, so that the road still gets lighter towards the car.
        private const double Fall = 2.5;

        /// <summary>
        /// What is let through in a direction: <paramref name="x"/> to the right and <paramref name="y"/> up, each from -1 to 1
        /// across the cookie as the pipeline lays it over the cone.
        /// </summary>
        public static float Share(float x, float y)
        {
            double wide = Math.Tan(Angle * 0.5 * Math.PI / 180.0), dip = Dip * Math.PI / 180.0;
            double down = Math.Sin(dip) - y * wide * Math.Cos(dip), far = Math.Sqrt(1.0 + (x * x + y * y) * wide * wide);
            double full = Math.Sin(Full * Math.PI / 180.0);
            return down <= full * far ? 1f : (float)Math.Pow(full * far / down, Fall);
        }

        /// <summary>The cookie, row by row from below, in sixteen bits: near the bumper so little is let through that eight would show as steps.</summary>
        public static ushort[] Cookie()
        {
            var pixels = new ushort[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = (ushort)Math.Round(65535.0 * Share((i % Size + 0.5f) / Size * 2f - 1f, (i / Size + 0.5f) / Size * 2f - 1f));
            return pixels;
        }
    }
}
