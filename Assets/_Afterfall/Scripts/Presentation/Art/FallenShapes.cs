using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// Small things that lie on a pavement after the fall, each lying on y = 0: clothes out of a suitcase, a wheel off a burnt-out
    /// car, splinters of a window. Seen from standing height and from a step away.
    /// </summary>
    public static class FallenShapes
    {
        /// <summary>What a corner is made of, for its color.</summary>
        public enum Matter { Cloth, Tire, Rim, Hole, Glass, Edge }

        public struct Corner
        {
            public Vector3 At, Normal;
            public Matter Of;

            /// <summary>How light it is against the rest of the thing (1 = as light).</summary>
            public float Shade;
        }

        /// <summary>Corners and triangles, clockwise from the front as in the engine.</summary>
        public sealed class Shape
        {
            public readonly List<Corner> Corners = new List<Corner>();
            public readonly List<int> Triangles = new List<int>();
        }

        // Half an outline each, from the top round the right side to the bottom, in metres, and where its middle is. Everything on it
        // can be seen from the middle.
        private static readonly Vector2[] Shirt = { new Vector2(.07f, .28f), new Vector2(.2f, .27f), new Vector2(.39f, .03f), new Vector2(.32f, -.1f), new Vector2(.2f, -.08f), new Vector2(.22f, -.35f) };
        private static readonly Vector2[] Trousers = { new Vector2(.17f, .4f), new Vector2(.2f, .2f), new Vector2(.19f, -.1f), new Vector2(.22f, -.47f), new Vector2(.11f, -.46f), new Vector2(.01f, .06f) };
        private static readonly Vector2[] Towel = { new Vector2(.09f, .25f), new Vector2(.21f, .22f), new Vector2(.25f, .05f), new Vector2(.23f, -.13f), new Vector2(.14f, -.23f), new Vector2(.05f, -.21f) };

        /// <summary>
        /// A shirt, trousers or a towel, dropped: a thin thing that lies flat along its edge and in a few low folds inside, all of one
        /// color. <paramref name="noise"/> gives 0 to 1 for a number.
        /// </summary>
        public static Shape Garment(Func<int, float> noise)
        {
            float kind = noise(0);
            Vector2[] half = kind < .45f ? Shirt : kind < .75f ? Trousers : Towel;
            int n = half.Length * 2;
            int bent = (int)(noise(6) * n);
            var outline = new Vector2[n];
            // Not laid out but dropped: narrower than it is, and leaning to one side.
            float slim = .78f + .2f * noise(2), lean = (noise(3) - .5f) * .35f, up = half == Shirt ? .1f : half == Trousers ? .2f : 0f;
            var middle = new Vector2(up * lean + (half == Trousers ? 0f : (noise(1) - .5f) * .04f), up);
            for (int i = 0; i < n; i++)
            {
                bool right = i < half.Length;
                Vector2 p = right ? half[i] : half[n - 1 - i];
                if (!right) p.X = -p.X;
                p.X = p.X * slim + p.Y * lean;
                outline[i] = p + new Vector2(noise(10 + i) - .5f, noise(40 + i) - .5f) * Math.Min(.024f, Math.Abs(p.X) * .3f);
                // Drawn in along its edge, and at one place folded under: toward the middle, so that no part lies across another.
                int from = Math.Min((i - bent + n) % n, (bent - i + n) % n);
                outline[i] = middle + (outline[i] - middle) * ((.86f + .2f * noise(160 + i)) * (from == 0 ? .5f : from == 1 ? .68f : 1f));
            }
            var s = new Shape();
            float height = .03f + .01f * noise(4), fold = noise(5) * 6.28f;
            Add(s, new Vector3(middle.X, height * .9f, middle.Y), Matter.Cloth);
            float across = noise(7) * 3.14f, cos = (float)Math.Cos(across) * 34f, sin = (float)Math.Sin(across) * 34f;
            foreach (float share in new[] { .42f, .76f, 1f })
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = Vector2.Lerp(middle, outline[i], share == 1f ? 1f : share + (noise((share < .5f ? 70 : 190) + i) - .5f) * .16f);
                    // Folds run across it one way; the hem lies on the ground.
                    float ridge = .5f + .5f * (float)Math.Sin(fold + p.X * cos + p.Y * sin);
                    Add(s, new Vector3(p.X, share == 1f ? .003f + .005f * noise(100 + i) : height * (.16f + .84f * ridge), p.Y), Matter.Cloth);
                }
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                Face(s, 0, 1 + i, 1 + next);
                for (int ring = 1; ring < 1 + 2 * n; ring += n)
                {
                    Face(s, ring + i, ring + n + i, ring + n + next);
                    Face(s, ring + i, ring + n + next, ring + next);
                }
            }
            Smooth(s);
            for (int i = 0; i < s.Corners.Count; i++)
            {
                Corner c = s.Corners[i];
                c.Shade = .94f + .1f * Math.Min(1f, c.At.Y / height) + .04f * (noise(130 + i) - .5f);
                s.Corners[i] = c;
            }
            return s;
        }

        // From the ground up the outside of a burnt tire, over it and down inside, and from there the rim to its middle: how far out
        // and how high.
        private static readonly Vector2[] TireSection = { new Vector2(.285f, 0f), new Vector2(.312f, .035f), new Vector2(.31f, .095f), new Vector2(.285f, .135f), new Vector2(.245f, .142f), new Vector2(.214f, .118f), new Vector2(.209f, .06f) };
        private static readonly Vector2[] RimSection = { new Vector2(.217f, .055f), new Vector2(.205f, .128f), new Vector2(.19f, .118f), new Vector2(.165f, .068f), new Vector2(.085f, .078f), new Vector2(.05f, .092f), new Vector2(0f, .092f) };

        /// <summary>A wheel that lies on its side, burnt down to the rim: what is left of the tire is a ring, and the rim sits sunk in it, about one axis.</summary>
        public static Shape Wheel(Func<int, float> noise)
        {
            const int sides = 20;
            var s = new Shape();
            float bend = noise(0) * 6.28f, bend2 = noise(1) * 6.28f;
            // The fire has eaten into the tire here and there.
            Rows(s, TireSection, sides, Matter.Tire, (a, p) => new Vector2(p.X, p.Y * (.9f + .1f * (float)Math.Sin(2f * a + bend) + .06f * (float)Math.Sin(5f * a + bend2))));
            Rows(s, RimSection, sides, Matter.Rim, (a, p) => p);
            Smooth(s);
            for (int i = 0; i < s.Corners.Count; i++)
            {
                Corner c = s.Corners[i];
                float a = (float)Math.Atan2(c.At.Z, c.At.X), r = (float)Math.Sqrt(c.At.X * c.At.X + c.At.Z * c.At.Z);
                // Five holes in the disc.
                if (c.Of == Matter.Rim && r > .07f && r < .18f && Math.Sin(5f * a + bend) > .45) c.Of = Matter.Hole;
                c.Shade = .85f + .3f * noise(20 + i % 97);
                s.Corners[i] = c;
            }
            return s;
        }

        /// <summary>
        /// Splinters strewn over a strip <paramref name="width"/> wide, from one line to another before the wall: small and dark, as glass
        /// on stone is, each with one long edge that catches the light.
        /// </summary>
        public static Shape Splinters(Func<int, float> noise, int count, float width, float from, float to)
        {
            var s = new Shape();
            for (int i = 0; i < count; i++)
            {
                int k = i * 8;
                // More small ones than big ones.
                float size = .01f + .033f * noise(k) * (.35f + .65f * noise(k)), turn = noise(k + 1) * 6.28f, narrow = .35f + .5f * noise(k + 2);
                var at = new Vector3((noise(k + 3) - .5f) * width, .002f + .004f * noise(k + 4), from + (to - from) * noise(k + 5));
                float sin = (float)Math.Sin(turn), cos = (float)Math.Cos(turn), tilt = (noise(k + 6) - .5f) * .35f;
                Vector3 P(float x, float z) => at + new Vector3(x * cos + z * sin, Math.Max(0f, x * tilt), z * cos - x * sin);
                Vector3 a = P(-size * narrow, -size), b = P(-size * narrow * .4f, size), c = P(size * narrow, -size * .3f * noise(k + 7));
                Vector3 up = Vector3.UnitY, normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
                if (normal.Y < 0f) normal = -normal;
                Flat(s, a, b, c, normal, Matter.Glass, .7f + .6f * noise(k + 7));
                // A few millimetres of its edge, just above it.
                Vector3 aside = Vector3.Normalize(Vector3.Cross(up, b - a)) * .0035f, over = up * .0012f;
                Flat(s, a + over, b + over, (a + b) * .5f + over + aside, normal, Matter.Edge, 1f);
            }
            return s;
        }

        private static void Rows(Shape s, Vector2[] section, int sides, Matter of, Func<float, Vector2, Vector2> bend)
        {
            int start = s.Corners.Count;
            foreach (Vector2 p in section)
                for (int i = 0; i < sides; i++)
                {
                    float a = i * 2f * (float)Math.PI / sides;
                    Vector2 q = bend(a, p);
                    Add(s, new Vector3((float)Math.Cos(a) * q.X, q.Y, (float)Math.Sin(a) * q.X), of);
                }
            for (int row = 0; row + 1 < section.Length; row++)
                for (int i = 0; i < sides; i++)
                {
                    int a = start + row * sides + i, b = start + row * sides + (i + 1) % sides, up = sides;
                    if (section[row + 1].X > 0f) Face(s, a, a + up, b + up);
                    Face(s, a, b + up, b);
                }
        }

        private static void Add(Shape s, Vector3 at, Matter of) => s.Corners.Add(new Corner { At = at, Of = of, Shade = 1f });

        private static void Face(Shape s, int a, int b, int c)
        {
            s.Triangles.Add(a);
            s.Triangles.Add(b);
            s.Triangles.Add(c);
        }

        private static void Flat(Shape s, Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Matter of, float shade)
        {
            int first = s.Corners.Count;
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) (b, c) = (c, b);
            foreach (Vector3 p in new[] { a, b, c }) s.Corners.Add(new Corner { At = p, Normal = normal, Of = of, Shade = shade });
            Face(s, first, first + 1, first + 2);
        }

        // Every corner faces the way its triangles do together, the bigger ones more.
        private static void Smooth(Shape s)
        {
            var sum = new Vector3[s.Corners.Count];
            for (int t = 0; t < s.Triangles.Count; t += 3)
            {
                int a = s.Triangles[t], b = s.Triangles[t + 1], c = s.Triangles[t + 2];
                Vector3 n = Vector3.Cross(s.Corners[b].At - s.Corners[a].At, s.Corners[c].At - s.Corners[a].At);
                sum[a] += n;
                sum[b] += n;
                sum[c] += n;
            }
            for (int i = 0; i < sum.Length; i++)
            {
                Corner c = s.Corners[i];
                c.Normal = sum[i].LengthSquared() > 1e-14f ? Vector3.Normalize(sum[i]) : Vector3.UnitY;
                s.Corners[i] = c;
            }
        }
    }
}
