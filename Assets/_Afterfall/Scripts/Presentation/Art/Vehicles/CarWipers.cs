using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The wipers of a windscreen, and what the shaders are told of them. An arm carries its foot, the lean and the bow of the pane in its
    /// vertices, and is swung by CarWiper of AfterfallCar.hlsl just as <see cref="Swung"/> does here; the pane carries the feet, so
    /// that it knows where it is wiped.
    /// </summary>
    internal sealed class CarWipers
    {
        /// <summary>How far they swing (radians), how far from the foot a blade begins and ends (m), and its slant at rest. The shaders know the same figures.</summary>
        public const float Sweep = 1.36f, Inner = 0.11f, Outer = 0.54f, Slant = 0.07f;

        /// <summary>The bow that a full figure stands for, in metres for each square metre aside.</summary>
        private const float FullBow = 0.4f;

        private static readonly Vector3 FootFrom = new Vector3(-1f, 0.5f, 0f), FootSpan = new Vector3(2f, 1f, 2.5f);

        public readonly Vector3[] Feet;

        /// <summary>Along the pane upwards, and out of it.</summary>
        public readonly Vector3 Up, Out;

        /// <summary>How far the pane falls back towards its sides: metres for each square metre from the middle.</summary>
        public readonly float Bow;

        /// <param name="feet">How far from the middle each wiper has its foot.</param>
        /// <param name="pane">The corners of the windscreen, or of one half of it.</param>
        public CarWipers(float[] feet, IReadOnlyList<CarVertex> pane)
        {
            // The leaning, bowed sheet nearest to all of them: z = at + lean y + bow x x.
            float y = pane.Average(v => v.P.Y), x = pane.Average(v => v.P.X * v.P.X), z = pane.Average(v => v.P.Z);
            float yy = 0f, xx = 0f, yx = 0f, yz = 0f, xz = 0f;
            foreach (CarVertex v in pane)
            {
                float dy = v.P.Y - y, dx = v.P.X * v.P.X - x, dz = v.P.Z - z;
                yy += dy * dy;
                xx += dx * dx;
                yx += dy * dx;
                yz += dy * dz;
                xz += dx * dz;
            }
            float all = yy * xx - yx * yx, lean = (yz * xx - xz * yx) / all, bow = (xz * yy - yz * yx) / all;
            Up = Vector3.Normalize(new Vector3(0f, 1f, lean));
            Out = new Vector3(0f, -Up.Z, Up.Y);
            Bow = Math.Clamp(-bow * Out.Z, 0f, FullBow);
            Feet = Array.ConvertAll(feet, at =>
            {
                float low = pane.Where(v => MathF.Abs(MathF.Abs(v.P.X) - MathF.Abs(at)) < 0.1f).Min(v => v.P.Y) + 0.03f * Up.Y;
                return new Vector3(at, low, z + lean * (low - y) + bow * (at * at - x));
            });
        }

        /// <summary>A point so far aside of a foot, up the pane and off it, in the frame of the vehicle.</summary>
        public Vector3 At(Vector3 foot, float aside, float up, float off) =>
            foot + new Vector3(aside, 0f, 0f) + Up * up + Out * (off - Bow * ((foot.X + aside) * (foot.X + aside) - foot.X * foot.X));

        /// <summary>What a part of the wiper with this foot is dressed in.</summary>
        public Func<CarVertex, CarVertex> Dress(Vector3 foot)
        {
            Vector3 f = (foot - FootFrom) / FootSpan;
            return v =>
            {
                v.C = new Vector4(f.X * f.X, f.Y * f.Y, f.Z * f.Z, 1f);
                v.K = new Vector4((float)CarStuff.Wiper, 0f, MathF.Max(0.02f, Bow / FullBow), Up.Y);
                return v;
            };
        }

        /// <summary>Tells the pane where it is wiped: the two feet and their height as its colour, its lean as its figure.</summary>
        public CarVertex Tell(CarVertex v)
        {
            float a = (Feet[0].X + 1f) * 0.5f, b = (Feet[Feet.Length - 1].X + 1f) * 0.5f, y = (Feet[0].Y + Feet[Feet.Length - 1].Y) * 0.5f - FootFrom.Y;
            v.C = new Vector4(a * a, b * b, y * y, v.C.W);
            v.K.W = Up.Y;
            return v;
        }

        /// <summary>Where a corner of a wiper is when the wiper has swung so far.</summary>
        public static Vector3 Swung(in CarVertex v, float angle)
        {
            Vector3 foot = new Vector3(MathF.Sqrt(v.C.X), MathF.Sqrt(v.C.Y), MathF.Sqrt(v.C.Z)) * FootSpan + FootFrom, d = v.P - foot;
            Vector3 up = new Vector3(0f, v.K.W, -MathF.Sqrt(1f - v.K.W * v.K.W)), off = new Vector3(0f, -up.Z, up.Y);
            float s = Vector3.Dot(d, up), sin = MathF.Sin(angle), cos = MathF.Cos(angle), aside = d.X * cos - s * sin;
            float x0 = foot.X + d.X, x1 = foot.X + aside;
            return foot + new Vector3(aside, 0f, 0f) + up * (d.X * sin + s * cos) + off * (Vector3.Dot(d, off) - MathF.Abs(v.K.Z) * FullBow * (x1 * x1 - x0 * x0));
        }

        /// <summary>Whether a spot of the pane, told as in <see cref="Tell"/>, lies where a blade passes.</summary>
        public static bool Wiped(in CarVertex pane, Vector3 at)
        {
            float up = (at.Y - MathF.Sqrt(pane.C.Z) - FootFrom.Y) / pane.K.W;
            foreach (float foot in new[] { MathF.Sqrt(pane.C.X) * 2f - 1f, MathF.Sqrt(pane.C.Y) * 2f - 1f })
            {
                float aside = at.X - foot, r = MathF.Sqrt(aside * aside + up * up), turn = MathF.Atan2(up, aside) - Slant;
                if (r > Inner && r < Outer && turn > 0f && turn < Sweep) return true;
            }
            return false;
        }
    }
}
