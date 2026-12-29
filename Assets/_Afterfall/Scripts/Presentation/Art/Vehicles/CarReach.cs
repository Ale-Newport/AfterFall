using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// Where somebody on foot stands who reaches into a vehicle, in the vehicle's own space: in the opening of a front door,
    /// between its leaf and the body, not before the outer face of the leaf; or bent over the edge of the open trunk or hood.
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
        /// the way passes <paramref name="outside"/> and <paramref name="inside"/> in order.
        /// </summary>
        public static bool Past(CarFigures f, CarDoor door, float degrees, float body, Vector3 from, Vector3 to, out Vector3 outside, out Vector3 inside)
        {
            float a = degrees * MathF.PI / 180f, length = door.Front - door.Back;
            var hinge = new Vector2(door.Side * Side(f, door), door.Front);
            Vector2 along = new Vector2(door.Side * MathF.Sin(a), -MathF.Cos(a)), across = new Vector2(along.Y, -along.X);
            Vector2 p = new Vector2(from.X, from.Z) - hinge, q = new Vector2(to.X, to.Z) - hinge;
            // One waypoint beyond the tip cuts both corners. Keep the whole capsule clear on both legs,
            // including the last 12 cm of each step where the controller starts the turn.
            float clearance = body + Leaf + 0.12f;
            Vector2 end = hinge + along * (length + clearance);
            Vector2 offset = new Vector2(door.Side * MathF.Cos(a), MathF.Sin(a)) * clearance;
            outside = new Vector3(end.X + offset.X, 0f, end.Y + offset.Y);
            inside = new Vector3(end.X - offset.X, 0f, end.Y - offset.Y);
            float before = Vector2.Dot(p, across), after = Vector2.Dot(q, across);
            // Even a straight path on the cabin side can graze the tip. Only the inner corner is needed then.
            Vector2 way = q - p, tip = along * length - p;
            float nearest = Math.Clamp(Vector2.Dot(tip, way) / MathF.Max(1e-6f, way.LengthSquared()), 0f, 1f);
            bool grazes = (tip - nearest * way).Length() < body + Leaf;
            if (before * after >= 0f)
            {
                outside = inside;
                return grazes && Vector2.Dot(p, along) >= length;
            }
            return grazes || Vector2.Dot(p + way * (before / (before - after)), along) < length;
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

        // Bent over an edge: how far beyond it the hands are, how far before it the body stands, and how far apart those two get at the
        // most. The flat end of a tailgate that is down comes up to the knees, and one steps closer to it than to a bumper. A lid that
        // hangs lower than this over whoever stands under it would be in their head.
        private const float In = 0.17f, Before = 0.5f, Gate = 0.3f, Stretch = 0.9f, Head = 1.7f;

        /// <summary>
        /// Where somebody stands to work with both hands in the trunk, the load space or on the bed or rack, or with
        /// <paramref name="hood"/> in front, over the engine; <paramref name="hand"/> is the place between the hands. A tailgate that is
        /// down (<paramref name="open"/>) keeps them farther off, and a lid that opens low. <paramref name="round"/> is where the way
        /// from <paramref name="from"/> goes round the corner of the body or the end of an open door, if it has to.
        /// </summary>
        public static Vector3 Over(CarFigures f, bool hood, bool open, float body, Vector3 from, out Vector3 hand, out Vector3? round)
        {
            // Reckoned outward from the middle of the vehicle, toward its front or its back.
            float way = hood ? 1f : -1f, skin = hood ? f.Nose : -f.Tail, edge = MathF.Max(skin, way * (hood ? f.HitchFront.Z : f.HitchRear.Z));
            float lid = -f.LidOpen.Z, up = f.LidOpen.Y - f.LidHand.Y;
            bool pair = !hood && Pair(f);
            bool down = !hood && open && up < -0.1f;
            if (down) edge = lid;
            float stand = edge + (down ? Gate : Before);
            if (!hood && up > 0.1f && f.LidOpen.Y < Head) stand = MathF.Max(stand, lid + 0.2f);
            // Below the lid and above the floor; over the top of a tailgate that is up, and on a rack.
            float y = hood ? f.BonnetHand.Y : f.LidLow <= 0f ? f.LidHand.Y + 0.05f : open ? f.LidLow + 0.2f : f.LidHand.Y - 0.1f;
            float room = MathF.Min(0.3f, f.Side * 0.4f), x = Math.Clamp(from.X, -room, room);
            hand = new Vector3(x, y, way * MathF.Max(skin - In, stand - Stretch));

            Vector2 here = new Vector2(MathF.Abs(from.X), from.Z * way), to = new Vector2(from.X < 0f ? -x : x, stand);
            var corner = new Vector2(f.Side, skin);
            Vector2 end = pair ? new Vector2(MathF.Abs(f.LidOpen.X), lid + 0.1f) : new Vector2(f.Side, edge);
            round = null;
            if (here.Y < skin || Apart(here, to, corner, end) < body * 0.8f)
            {
                Vector2 by = pair ? end + new Vector2(body * 0.5f, body * 1.3f) : end + new Vector2(body + Air, body + Air);
                round = new Vector3(from.X < 0f ? -by.X : by.X, 0f, by.Y * way);
            }
            return new Vector3(x, 0f, way * stand);
        }

        /// <summary>
        /// Whether somebody at <paramref name="at"/> stands behind the vehicle where its lid, tailgate or rear doors pass as they shut;
        /// <paramref name="clear"/> is as far straight back as they need, or with a pair of doors behind the left one, within reach of it.
        /// </summary>
        public static bool UnderLid(CarFigures f, float body, Vector3 at, out Vector3 clear)
        {
            clear = new Vector3(Pair(f) ? f.LidOpen.X * 0.45f : at.X, 0f, f.Tail - f.LidSweep - body);
            return at.Z < f.Tail && at.Z > f.Tail - f.LidSweep - body * 0.6f && MathF.Abs(at.X) < f.Side + body * 0.6f;
        }

        /// <summary>How near a way comes to a wall, both from one point to another.</summary>
        private static float Apart(Vector2 from, Vector2 to, Vector2 a, Vector2 b)
        {
            float least = float.MaxValue;
            const int steps = 24;
            Vector2 wall = b - a;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(from, to, i / (float)steps);
                least = MathF.Min(least, Vector2.Distance(p, a + wall * Math.Clamp(Vector2.Dot(p - a, wall) / MathF.Max(1e-6f, wall.LengthSquared()), 0f, 1f)));
            }
            return least;
        }

        /// <summary>Two doors at the back that open to the sides, not a lid or a tailgate.</summary>
        private static bool Pair(CarFigures f) => MathF.Abs(f.LidOpen.X) > f.Side * 0.9f;

        private static float Side(CarFigures f, CarDoor door) => MathF.Max(f.Side, MathF.Abs(door.Handle.X) - 0.02f);
    }
}
