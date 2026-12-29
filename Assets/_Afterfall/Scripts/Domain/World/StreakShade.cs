using System;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Which part of a light's streak on the wet street a tall vehicle leaves over. A streak is no picture of the light where it hangs:
    /// each piece of road before the eye mirrors it by itself, so a bus takes it from all the road from which it hides the light, though
    /// the light can be seen over its roof. What the vehicle hides from the eye does not count, as nobody sees whether it shines.
    /// </summary>
    public static class StreakShade
    {
        /// <summary>A vehicle as it stands on the road: a box round its middle, its nose the way (AheadX, AheadZ) of length 1 (m, world coordinates).</summary>
        public struct Box
        {
            public float X, Z, Foot, Top, AheadX, AheadZ, Half, Front, Back;
        }

        // Where the pieces of road lie that stand for the whole streak: before its brightest place a share of the way from the eye to
        // there, after it a share of the way from there to the light; and how bright they are beside it (AfterfallWetStreaks).
        private static readonly float[] Before = { 0.3f, 0.5f, 0.75f, 1f }, After = { 0.25f, 0.5f }, Bright = { 0.3f, 0.6f, 0.95f, 1f, 0.8f, 0.5f };

        /// <summary>The share of the streak that is left, 0 to 1, with the first <paramref name="count"/> vehicles in the street. The eye and the light in world coordinates.</summary>
        public static float Left(float eyeX, float eyeY, float eyeZ, float lightX, float lightY, float lightZ, Box[] boxes, int count)
        {
            float wayX = lightX - eyeX, wayZ = lightZ - eyeZ, far = (float)Math.Sqrt(wayX * wayX + wayZ * wayZ);
            if (far < 1f) return 1f;
            wayX /= far;
            wayZ /= far;
            // Bits of the pieces of road that somebody hides from the eye, and of those from which somebody hides the light.
            int hidden = 0, dark = 0, all = (1 << Bright.Length) - 1;
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                ref Box b = ref boxes[i];
                if (!Crosses(in b, eyeX, eyeZ, wayX, wayZ, out float near, out float past) || near >= far) continue;
                any = true;
                float eye = Math.Max(eyeY - b.Foot, 0.2f), light = Math.Max(lightY - b.Foot, 0.2f), tall = b.Top - b.Foot, mirror = far * eye / (eye + light);
                for (int k = 0; k < Bright.Length; k++)
                {
                    float at = k < Before.Length ? mirror * Before[k] : mirror + (far - mirror) * After[k - Before.Length];
                    // The eye's line comes down to the road there, and the light's goes up from it: each is lowest above the box at this end of it.
                    if (at > near && eye * (1f - Math.Min(at, past) / at) < tall) hidden |= 1 << k;
                    if (at < past && light * (Math.Max(at, near) - at) / (far - at) < tall) dark |= 1 << k;
                }
            }
            if (!any) return 1f;
            float sum = 0f, left = 0f;
            for (int k = 0; k < Bright.Length; k++)
            {
                if ((hidden & 1 << k) != 0) continue;
                sum += Bright[k];
                if ((dark & 1 << k) == 0) left += Bright[k];
            }
            // Nothing but the road right before it is in sight, which it keeps the light from.
            return hidden == all ? 0f : left / sum;
        }

        // Where a line over the road enters the box and leaves it. Not from within: the eye sits in that vehicle.
        private static bool Crosses(in Box b, float x, float z, float wayX, float wayZ, out float near, out float past)
        {
            float dx = b.X - x, dz = b.Z - z, along = dx * wayX + dz * wayZ, aside = dx * wayZ - dz * wayX, reach = b.Half + Math.Max(b.Front, -b.Back);
            near = past = 0f;
            if (along < -reach || Math.Abs(aside) > reach) return false;
            // In the frame of the vehicle: to its right and ahead.
            float fromX = -(dx * b.AheadZ - dz * b.AheadX), fromZ = -(dx * b.AheadX + dz * b.AheadZ), toX = wayX * b.AheadZ - wayZ * b.AheadX, toZ = wayX * b.AheadX + wayZ * b.AheadZ;
            near = float.MinValue;
            past = float.MaxValue;
            return Between(fromX, toX, -b.Half, b.Half, ref near, ref past) && Between(fromZ, toZ, b.Back, b.Front, ref near, ref past) && near > 0f;
        }

        private static bool Between(float from, float way, float low, float high, ref float near, ref float past)
        {
            if (Math.Abs(way) < 1e-6f) return from > low && from < high;
            float a = (low - from) / way, b = (high - from) / way;
            near = Math.Max(near, Math.Min(a, b));
            past = Math.Min(past, Math.Max(a, b));
            return near < past;
        }
    }
}
