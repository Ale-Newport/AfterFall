using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// How a tow chain lies between two vehicles: in a bow while it hangs free, and where the bow would go through the road, on the
    /// road, in a lazy curve that takes up what is left of its length. The links lie evenly along it.
    /// </summary>
    public sealed class CarChain
    {
        /// <summary>The middle of a link that lies on the ground, leaning on the next one, is this far above it.</summary>
        public const float Rest = 0.032f;

        // The curve is laid by so many short pieces; it winds at most so far to each side of the line between the hitches.
        private const int Pieces = 96;
        private const float Winds = 0.28f;

        private readonly Vector3[] _way = new Vector3[Pieces + 1];
        private readonly float[] _far = new float[Pieces + 1];

        /// <summary>The middle of each link, and the way the chain runs there.</summary>
        public readonly Vector3[] At, Along;

        public CarChain(int links)
        {
            At = new Vector3[links];
            Along = new Vector3[links];
        }

        /// <summary>Lays a chain of <paramref name="length"/> from <paramref name="a"/> to <paramref name="b"/>, over ground of that height under each end.</summary>
        public void Lay(Vector3 a, Vector3 b, float length, float groundA, float groundB)
        {
            float span = Vector3.Distance(a, b);
            float sag = span < length ? MathF.Sqrt(length * length - span * span) * 0.5f : 0.02f;
            int first = -1, last = -1;
            for (int i = 0; i <= Pieces; i++)
            {
                float t = i / (float)Pieces, floor = groundA + (groundB - groundA) * t + Rest;
                Vector3 p = a + (b - a) * t;
                p.Y -= sag * 4f * t * (1f - t);
                if (p.Y < floor && i > 0 && i < Pieces)
                {
                    p.Y = floor;
                    if (first < 0) first = i;
                    last = i;
                }
                _way[i] = p;
            }
            float spare = length - Measure();
            if (spare > 0f && last - first > 4)
            {
                // A wave of small height is longer than its line by the square of its slope over four.
                float lies = Vector3.Distance(_way[first], _way[last]), wide = MathF.Min(Winds, MathF.Sqrt(spare * MathF.Max(lies, 0.05f)) * 0.26f);
                Vector3 aside = Vector3.Cross(b - a, Vector3.UnitY);
                aside = aside.LengthSquared() > 1e-8f ? Vector3.Normalize(aside) : Vector3.UnitX;
                for (int i = first; i <= last; i++)
                {
                    float u = (i - first) / (float)(last - first) * MathF.PI;
                    _way[i] += aside * (wide * MathF.Sin(u) * MathF.Sin(3f * u + 0.6f));
                }
                Measure();
            }
            for (int i = 0, k = 1; i < At.Length; i++)
            {
                float far = _far[Pieces] * (i + 0.5f) / At.Length;
                while (k < Pieces && _far[k] < far) k++;
                Vector3 piece = _way[k] - _way[k - 1];
                float share = (far - _far[k - 1]) / MathF.Max(1e-6f, _far[k] - _far[k - 1]);
                At[i] = _way[k - 1] + piece * share;
                Along[i] = piece.LengthSquared() > 1e-12f ? Vector3.Normalize(piece) : Vector3.UnitZ;
            }
        }

        private float Measure()
        {
            for (int i = 1; i <= Pieces; i++) _far[i] = _far[i - 1] + Vector3.Distance(_way[i - 1], _way[i]);
            return _far[Pieces];
        }
    }
}
