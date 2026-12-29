using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The light that a tail lamp or an indicator throws on the road and on what stands there: a spot before the lamp and before the
    /// bumper, which often stands out further, whose cone leaves the body behind it. A hand's breadth from paint even a weak lamp burns
    /// a patch into it, with the edge of the cone around it.
    /// </summary>
    public static class CarGlow
    {
        /// <summary>The cone, the part of it in full strength, and how far below the horizon its middle points (degrees). Straight down is its edge.</summary>
        public const float Angle = 116f, Inner = 90f, Down = 32f;

        /// <summary>As far as the light reaches (meters).</summary>
        public const float Range = 6f;

        /// <summary>Where the light of a lamp at the front or the back sits, in the frame of the vehicle.</summary>
        public static Vector3 Before(CarFigures figures, Vector3 lamp, bool front)
        {
            float way = front ? 1f : -1f, bumper = way * (front ? figures.HitchFront : figures.HitchRear).Z, body = way * (front ? figures.Nose : figures.Tail);
            return new Vector3(lamp.X, lamp.Y, way * MathF.Max(way * lamp.Z + 0.12f, MathF.Max(bumper, body) + 0.05f));
        }

        /// <summary>
        /// Whether the open back stands in it: doors that swing out beside the lamps and a tailgate that drops below them come within a
        /// hand's breadth of the light. A single lid swings up and away from it.
        /// </summary>
        public static bool ReachesTheOpenBack(int lids, bool bed) => bed || lids > 1;

        /// <summary>The middle of its cone, away from the body.</summary>
        public static Vector3 Way(bool front) => new Vector3(0f, -MathF.Sin(Down * MathF.PI / 180f), (front ? 1f : -1f) * MathF.Cos(Down * MathF.PI / 180f));
    }
}
