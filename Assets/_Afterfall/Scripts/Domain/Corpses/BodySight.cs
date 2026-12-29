using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Corpses
{
    /// <summary>
    /// What somebody who goes about their day in a street does when a body lies on their way. They do not stroll past it: they
    /// stop short and look. Some then turn back and leave that crossing alone for a while, the others cross over and give it a
    /// berth. A body they have looked at once is no news to them, so one old body does not empty a street for good.
    /// </summary>
    public static class BodySight
    {
        /// <summary>How long they stand and look, and how long whoever turned back stays away from the crossing (s).</summary>
        public const float LookSeconds = 3.6f, WarySeconds = 240f;

        /// <summary>The share of them who turn back.</summary>
        public const float TurnBack = 0.6f;

        /// <summary>How far before a body they stop on their way, and from how far they see one while they wait to set out (m).</summary>
        public const float StopShort = 4.5f, SeenFromKerb = 9f;

        /// <summary>A body this near to the line they walk along is on their way, however far off it lies (m).</summary>
        public const float OnTheWay = 3f;

        /// <summary>The room they leave between themselves and a body, the most they go aside for it, and over how many metres (m).</summary>
        public const float Berth = 0.6f, MostAside = 2.2f, EaseOver = 3.2f;

        /// <summary>Farther than this from a crossing the feet of a body make no difference to anybody who walks there (m).</summary>
        public const float Beside = MostAside + Berth + CorpseRules.Length;

        /// <summary>A body on the ground: from its feet to its head, and since when it lies there.</summary>
        public readonly struct Lies
        {
            public readonly Vec3 Feet, Head;
            public readonly double Since;

            public Lies(CorpseState c)
            {
                Feet = c.Position;
                Head = c.Position + CorpseRules.Along(c) * CorpseRules.Length;
                Since = c.DiedAt;
            }

            public Vec3 Middle => Vec3.Lerp(Feet, Head, 0.5f);
        }

        /// <summary>
        /// Whether a body that is news since <paramref name="looked"/> makes somebody at <paramref name="at"/> stop, who walks
        /// from <paramref name="a"/> to <paramref name="b"/> or waits to. The nearest one counts, unless a wall hides it.
        /// </summary>
        public static bool News(List<Lies> bodies, Vec3 at, Vec3 a, Vec3 b, bool walking, double looked, Func<Vec3, Vec3, bool> hidden, out Vec3 body)
        {
            body = default;
            float best = float.MaxValue;
            foreach (Lies one in bodies)
            {
                if (one.Since <= looked) continue;
                Vec3 middle = one.Middle;
                float d = Vec3.DistanceXZ(middle, at);
                if (d >= best) continue;
                if (d > (walking ? StopShort : SeenFromKerb) && (walking || Off(middle, a, b) > OnTheWay)) continue;
                if (hidden != null && hidden(at, middle)) continue;
                best = d;
                body = middle;
            }
            return best < float.MaxValue;
        }

        /// <summary>Whether the one who looked at a body at <paramref name="looked"/> turns back. <paramref name="who"/> is their crossing.</summary>
        public static bool TurnsBack(int seed, int who, double looked) =>
            DeterministicRandom.Derive(seed, "street:" + who + ":body:" + (long)(looked * 4)).NextFloat() < TurnBack;

        /// <summary>
        /// How far to the right of the line from <paramref name="a"/> to <paramref name="b"/> somebody walks <paramref name="along"/>
        /// metres from its beginning (negative: to the left), so that they pass the bodies on it by the shorter way round. Nothing
        /// at either end, and eased in and out: it depends on where they are alone.
        /// </summary>
        public static float Aside(List<Lies> bodies, Vec3 a, Vec3 b, float along)
        {
            if (bodies.Count == 0) return 0f;
            float length = Vec3.DistanceXZ(a, b);
            if (length < 1f) return 0f;
            var way = new Vec3((b.X - a.X) / length, 0f, (b.Z - a.Z) / length);
            float right = Clear(bodies, a, way, length, 1f), left = Clear(bodies, a, way, length, -1f);
            if (right <= 0f && left <= 0f) return 0f;
            float side = right <= left ? 1f : -1f, most = 0f, room = Math.Min(right, left);
            foreach (Lies one in bodies)
            {
                Span(one, a, way, side, out float from, out float to, out float near, out float far);
                if (to < 0f || from > length || near > room || far < 0f) continue;
                float off = along < from ? from - along : along > to ? along - to : 0f;
                most = Math.Max(most, far * Ease(1f - off / EaseOver));
            }
            return side * Math.Min(MostAside, most) * Ease(Math.Min(along, length - along) / 1.5f);
        }

        /// <summary>How far to one side of the line somebody has to go to be clear of every body on it and beside those.</summary>
        private static float Clear(List<Lies> bodies, Vec3 a, Vec3 way, float length, float side)
        {
            float room = 0f;
            for (int pass = 0; pass < 4; pass++)
            {
                float before = room;
                foreach (Lies one in bodies)
                {
                    Span(one, a, way, side, out float from, out float to, out float near, out float far);
                    if (to >= 0f && from <= length && near <= room && far > room) room = far;
                }
                if (room == before) break;
            }
            return room;
        }

        /// <summary>Where a body lies along the line, and between which metres to the given side of it nobody can walk.</summary>
        private static void Span(Lies one, Vec3 a, Vec3 way, float side, out float from, out float to, out float near, out float far)
        {
            Vec3 f = one.Feet - a, h = one.Head - a;
            float f1 = f.X * way.X + f.Z * way.Z, h1 = h.X * way.X + h.Z * way.Z;
            float f2 = (f.X * way.Z - f.Z * way.X) * side, h2 = (h.X * way.Z - h.Z * way.X) * side;
            from = Math.Min(f1, h1) - 0.3f;
            to = Math.Max(f1, h1) + 0.3f;
            near = Math.Min(f2, h2) - Berth;
            far = Math.Max(f2, h2) + Berth;
        }

        private static float Ease(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);

        private static float Off(Vec3 p, Vec3 a, Vec3 b)
        {
            float x = b.X - a.X, z = b.Z - a.Z, l = x * x + z * z;
            float t = l < 1e-4f ? 0f : Math.Max(0f, Math.Min(1f, ((p.X - a.X) * x + (p.Z - a.Z) * z) / l));
            return Vec3.DistanceXZ(p, new Vec3(a.X + x * t, 0f, a.Z + z * t));
        }
    }
}
