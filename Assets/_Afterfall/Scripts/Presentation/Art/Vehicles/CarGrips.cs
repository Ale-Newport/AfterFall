using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>How a hand takes the steering wheel or handlebar, in the vehicle's own space.</summary>
    public struct CarGrip
    {
        /// <summary>The middle of what is gripped, which way the palm faces there, and which way the fingers leave the palm before they close.</summary>
        public Vector3 Point, Palm, Fingers;

        /// <summary>The way the gripped thing runs there, on the side of the thumb.</summary>
        public Vector3 Along;
    }

    /// <summary>
    /// The driver's hands. A closed fist is a tunnel across the fingers, so what it holds has to run across them too: on a rim the
    /// palms press inward from the outside, the fingers go over the far side and come back within the rim, the thumbs lie on the near
    /// side. The hold is a little askew, as everybody's is: the bar crosses the palm from the root of the forefinger to the heel of
    /// the hand, which spares the wrists about twenty degrees.
    /// </summary>
    public static class CarGrips
    {
        private const float Deg = MathF.PI / 180f;

        /// <summary>The hands rest this far above the middle of the rim, clear of its spokes, and go this far round at full lock (degrees).</summary>
        public const float Rest = 14f, Turn = 40f;

        /// <summary>How far a handlebar swings at full lock (degrees): the rider leans in to it as it is, and more would take the outer grip out of reach.</summary>
        public const float BarTurn = 6f;

        /// <summary>How far the fingers lean toward the thumb's side, and how far the palm turns to the road (degrees).</summary>
        public const float Askew = 20f, Tuck = 10f;

        /// <summary>A steering wheel; <paramref name="steer"/> is -1 left .. 1 right, and to the right the left hand goes up.</summary>
        public static CarGrip Rim(CarFigures f, bool right, float steer)
        {
            float side = right ? 1f : -1f, a = (Rest - side * steer * Turn) * Deg;
            Matrix4x4 lean = Matrix4x4.CreateRotationX(f.SteeringLean * Deg);
            Vector3 On(float x, float y, float z) => Vector3.TransformNormal(new Vector3(x * side, y, z), lean);
            Vector3 outward = On(MathF.Cos(a), MathF.Sin(a), 0f), along = On(-MathF.Sin(a), MathF.Cos(a), 0f), ahead = On(0f, 0f, 1f);
            Vector3 palm = ahead * MathF.Sin(Tuck * Deg) - outward * MathF.Cos(Tuck * Deg), fingers = ahead * MathF.Cos(Tuck * Deg) + outward * MathF.Sin(Tuck * Deg);
            return new CarGrip { Point = f.SteeringWheel + outward * f.SteeringRadius, Palm = palm, Fingers = fingers * MathF.Cos(Askew * Deg) + along * MathF.Sin(Askew * Deg), Along = along };
        }

        /// <summary>A handlebar, palms down: it swings about its column, so to the right the left grip goes forward.</summary>
        public static CarGrip Bar(CarFigures f, bool right, float steer)
        {
            float side = right ? 1f : -1f;
            Matrix4x4 swing = Matrix4x4.CreateRotationY(steer * BarTurn * Deg);
            Vector3 along = Vector3.TransformNormal(Vector3.UnitX, swing);
            return new CarGrip { Point = f.SteeringWheel + along * (side * f.SteeringRadius), Palm = -Vector3.UnitY, Fingers = Vector3.TransformNormal(Vector3.UnitZ, swing), Along = along * -side };
        }
    }
}
