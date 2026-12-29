using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// A hose or a line that hangs between two ends which move: a round tube along the way it takes, laid anew each time in the same
    /// arrays. All of it is given from the first end on, not from the middle of the world, so that it stays exact far out.
    /// </summary>
    public sealed class SlackLine
    {
        private readonly int _sides;
        private readonly Vector3[] _way;

        /// <summary>The corners of the tube's rings, and which way they look.</summary>
        public readonly Vector3[] Corners, Outwards;

        public readonly ushort[] Triangles;

        public float Radius { get; }

        /// <summary>The middle of the tube at each of its rings, from the first end on.</summary>
        public ReadOnlySpan<Vector3> Way => _way;

        /// <summary>The corners of the box round it.</summary>
        public Vector3 Low { get; private set; }
        public Vector3 High { get; private set; }

        public SlackLine(int pieces, int sides, float radius)
        {
            _sides = sides;
            Radius = radius;
            _way = new Vector3[pieces + 1];
            Corners = new Vector3[_way.Length * sides];
            Outwards = new Vector3[Corners.Length];
            Triangles = new ushort[pieces * sides * 6];
            int n = 0;
            for (int i = 0; i < pieces; i++)
                for (int s = 0; s < sides; s++)
                {
                    int next = (s + 1) % sides, a = i * sides + s, b = i * sides + next, c = a + sides, d = b + sides;
                    foreach (int corner in new[] { a, c, b, b, c, d }) Triangles[n++] = (ushort)corner;
                }
        }

        /// <summary>Lets it sag by so much from its first end to one that is <paramref name="to"/> away, nowhere lower than <paramref name="floor"/>.</summary>
        public void Hang(Vector3 to, float sag, float floor)
        {
            for (int i = 0; i < _way.Length; i++)
            {
                float t = i / (float)(_way.Length - 1);
                _way[i] = to * t - Vector3.UnitY * (sag * 4f * t * (1f - t));
            }
            Lay(floor);
        }

        /// <summary>
        /// Lets it leave its first end along <paramref name="leaves"/> and come to the other, <paramref name="to"/> away, against
        /// <paramref name="comes"/>: the longer those two, the farther it swings out there.
        /// </summary>
        public void Bend(Vector3 leaves, Vector3 to, Vector3 comes, float floor)
        {
            Vector3 b = leaves, c = to + comes;
            for (int i = 0; i < _way.Length; i++)
            {
                float t = i / (float)(_way.Length - 1), u = 1f - t;
                _way[i] = b * (3f * u * u * t) + c * (3f * u * t * t) + to * (t * t * t);
            }
            Lay(floor);
        }

        private void Lay(float floor)
        {
            int last = _way.Length - 1;
            // The ends are held where they are.
            for (int i = 1; i < last; i++) _way[i].Y = MathF.Max(_way[i].Y, floor + Radius);
            Vector3 low = Vector3.Zero, high = Vector3.Zero, side = Vector3.Zero;
            for (int i = 0; i <= last; i++)
            {
                Vector3 along = Unit(_way[Math.Min(i + 1, last)] - _way[Math.Max(i - 1, 0)], Vector3.UnitY);
                // Each ring is turned as the one before it, or the tube would be wrung.
                if (i == 0) side = Vector3.Cross(along, MathF.Abs(along.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX);
                side = Unit(side - along * Vector3.Dot(side, along), Vector3.UnitX);
                Vector3 other = Vector3.Cross(side, along);
                for (int s = 0; s < _sides; s++)
                {
                    float a = s * MathF.PI * 2f / _sides;
                    Vector3 outwards = side * MathF.Cos(a) + other * MathF.Sin(a);
                    Outwards[i * _sides + s] = outwards;
                    Corners[i * _sides + s] = _way[i] + outwards * Radius;
                }
                low = Vector3.Min(low, _way[i]);
                high = Vector3.Max(high, _way[i]);
            }
            Low = low - new Vector3(Radius);
            High = high + new Vector3(Radius);
        }

        private static Vector3 Unit(Vector3 v, Vector3 fallback)
        {
            float length = v.Length();
            return length > 1e-6f ? v / length : fallback;
        }
    }
}
