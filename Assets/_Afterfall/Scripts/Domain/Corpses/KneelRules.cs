using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Corpses
{
    /// <summary>
    /// Where somebody goes down on one knee to search a body: beside its chest, or as much farther down towards the pockets, or up
    /// to the shoulder, as it takes to have no arm or leg that lies out there under the foot, the knee or the shin.
    /// </summary>
    public static class KneelRules
    {
        /// <summary>How far from the middle of the body one kneels (m): as near as this, and no farther than that.</summary>
        public const float Beside = 0.56f, Farthest = 0.72f;

        /// <summary>How far down from the chest, and how far up, the place may lie (m); the hands go down with it as far as the hips.</summary>
        public const float MostDown = 0.5f, MostUp = 0.45f, HipsDown = 0.35f;

        /// <summary>The room that is enough between a leg of the one who kneels and a limb on the ground (m).</summary>
        public const float Enough = 0.035f;

        /// <summary>
        /// What of somebody who kneels is on the ground, from where they stand: ahead of it (Z) and to the right (X). The left foot, and
        /// the right leg from the knee to the toes; and half of how wide they are.
        /// </summary>
        public static readonly Vec3 Heel = new Vec3(-0.15f, 0f, 0.04f), Toes = new Vec3(-0.185f, 0f, 0.26f), Knee = new Vec3(0.17f, 0f, 0.09f), Ankle = new Vec3(0.15f, 0f, -0.32f);

        private const float FootWide = 0.045f, ShinWide = 0.06f;

        /// <summary>A part of an arm or a leg on the ground, seen from above in the body's own space, and half of how thick it is.</summary>
        public readonly struct Limb
        {
            public readonly Vec3 From, To;
            public readonly float Thick;

            public Limb(Vec3 from, Vec3 to, float thick)
            {
                From = from;
                To = to;
                Thick = thick;
            }
        }

        /// <summary>A place to kneel in the body's own space, what the hands go for from there, and the least room a leg has (below nought: it is on a limb).</summary>
        public struct Place
        {
            public Vec3 Spot, Hands;
            public float Room;
        }

        /// <summary>
        /// The best place on one side of a body: <paramref name="side"/> 1 to the right of its space, -1 to the left. <paramref name="chest"/>
        /// is the middle of the chest there, <paramref name="head"/> 1 when the head lies along +Z from it and -1 the other way.
        /// </summary>
        public static Place Choose(Vec3 chest, IReadOnlyList<Limb> limbs, float side, float head)
        {
            Place best = default;
            float least = float.MaxValue;
            for (float off = Beside; off < Farthest + 0.01f; off += 0.04f)
                for (float up = MostUp; up > -MostDown - 0.01f; up -= 0.05f)
                {
                    var at = new Place { Spot = new Vec3(chest.X + side * off, chest.Y, chest.Z + head * up), Hands = new Vec3(chest.X, chest.Y, chest.Z + head * Math.Max(-HipsDown, Math.Min(0f, up))) };
                    at.Room = RoomAt(at, limbs);
                    // Beside the chest is best; what is too narrow is worse than any way, and the narrower the worse.
                    float cost = Math.Abs(up) + (off - Beside) * 1.5f + (at.Room < Enough ? 10f - at.Room * 100f : 0f);
                    if (cost >= least) continue;
                    least = cost;
                    best = at;
                }
            return best;
        }

        /// <summary>The least room between the legs of somebody who kneels at a place and the limbs on the ground (m).</summary>
        public static float RoomAt(Place at, IReadOnlyList<Limb> limbs)
        {
            Vec3 ahead = new Vec3(at.Hands.X - at.Spot.X, 0f, at.Hands.Z - at.Spot.Z).Normalized, right = new Vec3(ahead.Z, 0f, -ahead.X);
            Vec3 heel = From(at.Spot, ahead, right, Heel), toes = From(at.Spot, ahead, right, Toes), knee = From(at.Spot, ahead, right, Knee), ankle = From(at.Spot, ahead, right, Ankle);
            float room = float.MaxValue;
            for (int i = 0; i < limbs.Count; i++)
                room = Math.Min(room, Math.Min(Apart(heel, toes, limbs[i]) - FootWide, Apart(knee, ankle, limbs[i]) - ShinWide) - limbs[i].Thick);
            return room;
        }

        private static Vec3 From(Vec3 spot, Vec3 ahead, Vec3 right, Vec3 at) => spot + ahead * at.Z + right * at.X;

        /// <summary>The distance between two lines on the ground, 0 where they cross.</summary>
        private static float Apart(Vec3 a, Vec3 b, Limb l)
        {
            float d1 = Turn(l.From, l.To, a), d2 = Turn(l.From, l.To, b), d3 = Turn(a, b, l.From), d4 = Turn(a, b, l.To);
            if (d1 * d2 < 0f && d3 * d4 < 0f) return 0f;
            return Math.Min(Math.Min(ToLine(a, l.From, l.To), ToLine(b, l.From, l.To)), Math.Min(ToLine(l.From, a, b), ToLine(l.To, a, b)));
        }

        private static float Turn(Vec3 a, Vec3 b, Vec3 p) => (b.X - a.X) * (p.Z - a.Z) - (b.Z - a.Z) * (p.X - a.X);

        private static float ToLine(Vec3 p, Vec3 a, Vec3 b)
        {
            float x = b.X - a.X, z = b.Z - a.Z, long2 = x * x + z * z;
            float t = long2 < 1e-9f ? 0f : Math.Max(0f, Math.Min(1f, ((p.X - a.X) * x + (p.Z - a.Z) * z) / long2));
            return Vec3.DistanceXZ(p, new Vec3(a.X + x * t, 0f, a.Z + z * t));
        }
    }
}
