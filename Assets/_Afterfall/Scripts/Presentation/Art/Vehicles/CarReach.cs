using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// Where somebody on foot stands who reaches into a vehicle, in the vehicle's own space: in the opening of a front door,
    /// between its leaf and the body, not before the outer face of the leaf.
    /// </summary>
    public static class CarReach
    {
        // The leaf with its trim and pocket takes this much of the opening; and as much air stays between a body and the sill.
        private const float Leaf = 0.09f, Air = 0.03f;

        /// <summary>How far a hand gets from the middle of the body into the cabin, bent over the sill.</summary>
        public const float Arm = 1.05f;

        /// <summary>The spot in the opening of <paramref name="door"/>, which stands open by so many degrees, as near its hinge as a body so thick fits.</summary>
        public static Vector3 Opening(CarFigures f, CarDoor door, float degrees, float body)
        {
            float a = degrees * MathF.PI / 180f, aside = body + Air;
            float back = (body + Leaf + aside * MathF.Cos(a)) / MathF.Sin(a);
            return new Vector3(door.Side * (Side(f, door) + aside), 0f, door.Front - MathF.Min(back, door.Front - door.Back));
        }

        /// <summary>
        /// Whether the way from one spot to another beside the vehicle leads through the open leaf of the door; then
        /// <paramref name="round"/> is where it goes round the leaf's end.
        /// </summary>
        public static bool Past(CarFigures f, CarDoor door, float degrees, float body, Vector3 from, Vector3 to, out Vector3 round)
        {
            float a = degrees * MathF.PI / 180f, length = door.Front - door.Back;
            var hinge = new Vector2(door.Side * Side(f, door), door.Front);
            Vector2 along = new Vector2(door.Side * MathF.Sin(a), -MathF.Cos(a)), across = new Vector2(along.Y, -along.X);
            Vector2 p = new Vector2(from.X, from.Z) - hinge, q = new Vector2(to.X, to.Z) - hinge;
            Vector2 end = hinge + along * (length + body * 1.5f);
            round = new Vector3(end.X, 0f, end.Y);
            float before = Vector2.Dot(p, across), after = Vector2.Dot(q, across);
            if (before * after >= 0f) return false;
            float share = before / (before - after), at = Vector2.Dot(p + (q - p) * share, along);
            // Beyond the end a shoulder may still brush it.
            Vector2 way = Vector2.Normalize(q - p), tip = along * length - p;
            return at < length || MathF.Abs(tip.X * way.Y - tip.Y * way.X) < body * 0.6f;
        }

        /// <summary>Whether the leaf of an open door would meet a body at <paramref name="at"/> as it shuts; <paramref name="clear"/> is a spot beyond its end, from where a hand still gets to it.</summary>
        public static bool Swept(CarFigures f, CarDoor door, float degrees, float body, Vector3 at, out Vector3 clear)
        {
            float a = degrees * MathF.PI / 180f, length = door.Front - door.Back;
            var hinge = new Vector2(door.Side * Side(f, door), door.Front);
            Vector2 beyond = hinge + Vector2.Normalize(new Vector2(door.Side * 0.43f, -0.9f)) * (length + body);
            clear = new Vector3(beyond.X, 0f, beyond.Y);
            Vector2 p = new Vector2(at.X, at.Z) - hinge;
            // Behind the leaf (between it and the side), and nearer to the hinge than its end.
            return p.X * door.Side > 0f && -p.Y * MathF.Sin(a) - p.X * door.Side * MathF.Cos(a) > 0f && p.Length() < length + body * 0.8f;
        }

        /// <summary>The hands of somebody who reaches for <paramref name="point"/> from <paramref name="spot"/>: there, or as far toward it as arms go.</summary>
        public static Vector3 Hand(Vector3 spot, Vector3 point)
        {
            var way = new Vector2(point.X - spot.X, point.Z - spot.Z);
            float far = way.Length();
            if (far <= Arm) return point;
            way *= Arm / far;
            return new Vector3(spot.X + way.X, point.Y, spot.Z + way.Y);
        }

        private static float Side(CarFigures f, CarDoor door) => MathF.Max(f.Side, MathF.Abs(door.Handle.X) - 0.02f);
    }
}
