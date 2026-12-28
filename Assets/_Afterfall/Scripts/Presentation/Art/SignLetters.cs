using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The lettering of house names, shop signs and way signs: a plain upright signwriter's alphabet of even strokes, drawn as
    /// flat triangles, so a sign needs neither a font nor a texture and is part of the mesh of its building. Measures are in
    /// capital heights: a letter stands on 0 and reaches 1.
    /// </summary>
    public static class SignLetters
    {
        /// <summary>One character: its outline points as x, y pairs, the triangles over them (clockwise seen from the front) and its width.</summary>
        public sealed class Glyph
        {
            public float[] Points;
            public int[] Triangles;
            public float Width;
        }

        private const float T = 0.155f;
        private const float Gap = 0.17f;
        private const float Space = 0.38f;

        // How much wider the upright strokes of the bold alphabet are: those are what grows thin along a wall.
        private const float Bolder = 0.07f;

        private static readonly Dictionary<char, Glyph> Glyphs = Draw();
        private static readonly Dictionary<char, Glyph> Bold = Embolden(Glyphs);

        /// <summary>The glyph of a character of a sign's text, or null for a space and what no sign writes.</summary>
        public static Glyph Of(char c, bool bold = false) => (bold ? Bold : Glyphs).TryGetValue(Plain(c), out Glyph g) ? g : null;

        /// <summary>Width of a line of text, without the space after its last letter.</summary>
        public static float Width(string text, bool bold = false)
        {
            float at = 0f;
            for (int i = 0; i < text.Length; i++) at += Advance(text, i, bold);
            return Math.Max(0f, at - Gap);
        }

        /// <summary>How far the next letter starts from this one; letters that lean into each other stand closer.</summary>
        public static float Advance(string text, int i, bool bold = false)
        {
            Glyph g = Of(text[i], bold);
            if (g == null) return text[i] == ' ' ? Space : 0f;
            char a = Plain(text[i]), b = i + 1 < text.Length ? Plain(text[i + 1]) : ' ';
            bool lean = (a == 'A' && "VWYT'".IndexOf(b) >= 0) || (b == 'A' && "VWYTPF".IndexOf(a) >= 0) || (a == 'L' && "VWYT'".IndexOf(b) >= 0) || (a == 'T' && b == 'J');
            return g.Width + Gap - (lean ? 0.12f : 0f);
        }

        /// <summary>The capital height at which a line is no wider than <paramref name="width"/>, at most <paramref name="most"/>.</summary>
        public static float Fit(string text, float width, float most, bool bold = false)
        {
            float w = Width(text, bold);
            return w <= 0f ? most : Math.Min(most, width / w);
        }

        private static char Plain(char c)
        {
            switch (c)
            {
                case '’':
                case '‘': return '\'';
                case '—': return '–';
                default: return char.ToUpperInvariant(c);
            }
        }

        // Every letter drawn twice, one a little to the right of the other.
        private static Dictionary<char, Glyph> Embolden(Dictionary<char, Glyph> plain)
        {
            var all = new Dictionary<char, Glyph>();
            foreach (KeyValuePair<char, Glyph> g in plain)
            {
                float[] from = g.Value.Points;
                int[] over = g.Value.Triangles;
                var points = new float[from.Length * 2];
                var triangles = new int[over.Length * 2];
                for (int i = 0; i < from.Length; i++)
                {
                    points[i] = from[i];
                    points[from.Length + i] = from[i] + (i % 2 == 0 ? Bolder : 0f);
                }
                for (int i = 0; i < over.Length; i++)
                {
                    triangles[i] = over[i];
                    triangles[over.Length + i] = over[i] + from.Length / 2;
                }
                all[g.Key] = new Glyph { Points = points, Triangles = triangles, Width = g.Value.Width + Bolder };
            }
            return all;
        }

        // ------------------------------------------------------------------ the alphabet

        private static Dictionary<char, Glyph> Draw()
        {
            var all = new Dictionary<char, Glyph>();
            Pen p = null;
            void Letter(char c, float width, Action draw)
            {
                p = new Pen();
                draw();
                all[c] = p.Done(width);
            }
            void Bar(float x0, float y0, float x1, float y1) => p.Bar(x0, y0, x1, y1);
            void Slant(float x0, float y0, float x1, float y1) => p.Slant(x0, y0, x1, y1);
            void Arc(float cx, float cy, float rx, float ry, float from, float to) => p.Arc(cx, cy, rx, ry, from, to);

            Letter('A', 0.8f, () => { Slant(0.09f, 0f, 0.36f, 1f); Slant(0.71f, 0f, 0.44f, 1f); Bar(0.2f, 0.22f, 0.6f, 0.35f); });
            Letter('B', 0.67f, () => { Bar(0f, 0f, T, 1f); Bar(T, 1f - T, 0.35f, 1f); Bar(T, 0.44f, 0.35f, 0.44f + T); Bar(T, 0f, 0.35f, T); Arc(0.35f, 0.72f, 0.28f, 0.28f, 90f, -90f); Arc(0.35f, 0.2975f, 0.32f, 0.2975f, 90f, -90f); });
            Letter('C', 0.72f, () => Arc(0.39f, 0.5f, 0.39f, 0.5f, 48f, 312f));
            Letter('D', 0.73f, () => { Bar(0f, 0f, T, 1f); Bar(T, 1f - T, 0.33f, 1f); Bar(T, 0f, 0.33f, T); Arc(0.33f, 0.5f, 0.4f, 0.5f, 90f, -90f); });
            Letter('E', 0.58f, () => { Bar(0f, 0f, T, 1f); Bar(T, 1f - T, 0.57f, 1f); Bar(T, 0.43f, 0.52f, 0.43f + T); Bar(T, 0f, 0.58f, T); });
            Letter('F', 0.56f, () => { Bar(0f, 0f, T, 1f); Bar(T, 1f - T, 0.56f, 1f); Bar(T, 0.41f, 0.5f, 0.41f + T); });
            Letter('G', 0.76f, () => { Arc(0.39f, 0.5f, 0.39f, 0.5f, 48f, 322f); Bar(0.42f, 0.37f, 0.76f, 0.37f + T); Bar(0.76f - T, 0.14f, 0.76f, 0.37f); });
            Letter('H', 0.72f, () => { Bar(0f, 0f, T, 1f); Bar(0.72f - T, 0f, 0.72f, 1f); Bar(T, 0.43f, 0.72f - T, 0.43f + T); });
            Letter('I', T, () => Bar(0f, 0f, T, 1f));
            Letter('J', 0.52f, () => { Bar(0.52f - T, 0.3f, 0.52f, 1f); Arc(0.25f, 0.3f, 0.27f, 0.3f, 0f, -165f); });
            Letter('K', 0.72f, () => { Bar(0f, 0f, T, 1f); Slant(0.13f, 0.33f, 0.61f, 1f); Slant(0.62f, 0f, 0.31f, 0.6f); });
            Letter('L', 0.54f, () => { Bar(0f, 0f, T, 1f); Bar(T, 0f, 0.54f, T); });
            Letter('M', 0.88f, () => { Bar(0f, 0f, T, 1f); Bar(0.88f - T, 0f, 0.88f, 1f); Slant(0.44f, 0.26f, 0.1f, 1f); Slant(0.44f, 0.26f, 0.78f, 1f); });
            Letter('N', 0.74f, () => { Bar(0f, 0f, T, 1f); Bar(0.74f - T, 0f, 0.74f, 1f); Slant(0.645f, 0f, 0.095f, 1f); });
            Letter('O', 0.82f, () => Arc(0.41f, 0.5f, 0.41f, 0.5f, 90f, 450f));
            Letter('P', 0.64f, () => { Bar(0f, 0f, T, 1f); Bar(T, 1f - T, 0.34f, 1f); Bar(T, 0.4f, 0.34f, 0.4f + T); Arc(0.34f, 0.7f, 0.3f, 0.3f, 90f, -90f); });
            Letter('Q', 0.84f, () => { Arc(0.41f, 0.5f, 0.41f, 0.5f, 90f, 450f); Slant(0.74f, -0.04f, 0.5f, 0.3f); });
            Letter('R', 0.7f, () => { Bar(0f, 0f, T, 1f); Bar(T, 1f - T, 0.34f, 1f); Bar(T, 0.4f, 0.34f, 0.4f + T); Arc(0.34f, 0.7f, 0.3f, 0.3f, 90f, -90f); Slant(0.6f, 0f, 0.36f, 0.45f); });
            Letter('S', 0.66f, () => { Arc(0.33f, 0.7175f, 0.31f, 0.2825f, 28f, 270f); Arc(0.33f, 0.295f, 0.33f, 0.295f, 90f, -152f); });
            Letter('T', 0.66f, () => { Bar(0f, 1f - T, 0.66f, 1f); Bar(0.33f - T / 2f, 0f, 0.33f + T / 2f, 1f - T); });
            Letter('U', 0.72f, () => { Bar(0f, 0.36f, T, 1f); Bar(0.72f - T, 0.36f, 0.72f, 1f); Arc(0.36f, 0.36f, 0.36f, 0.36f, 180f, 360f); });
            Letter('V', 0.78f, () => { Slant(0.35f, 0f, 0.09f, 1f); Slant(0.43f, 0f, 0.69f, 1f); });
            Letter('W', 1.12f, () => { Slant(0.29f, 0f, 0.09f, 1f); Slant(0.35f, 0f, 0.53f, 1f); Slant(0.77f, 0f, 0.59f, 1f); Slant(0.83f, 0f, 1.03f, 1f); });
            Letter('X', 0.74f, () => { Slant(0.1f, 0f, 0.63f, 1f); Slant(0.64f, 0f, 0.11f, 1f); });
            Letter('Y', 0.74f, () => { Slant(0.37f, 0.36f, 0.1f, 1f); Slant(0.37f, 0.36f, 0.64f, 1f); Bar(0.37f - T / 2f, 0f, 0.37f + T / 2f, 0.45f); });
            Letter('Z', 0.64f, () => { Bar(0.02f, 1f - T, 0.62f, 1f); Bar(0f, 0f, 0.64f, T); Slant(0.12f, 0.1f, 0.52f, 0.9f); });
            Letter('É', 0.58f, () => { Bar(0f, 0f, T, 1f); Bar(T, 1f - T, 0.57f, 1f); Bar(T, 0.43f, 0.52f, 0.43f + T); Bar(T, 0f, 0.58f, T); Slant(0.27f, 1.07f, 0.4f, 1.25f); });

            Letter('0', 0.7f, () => Arc(0.35f, 0.5f, 0.35f, 0.5f, 90f, 450f));
            Letter('1', 0.4f, () => { Bar(0.4f - T, 0f, 0.4f, 1f); p.Four(0f, 0.86f, 0.4f - T, 1f, 0.4f - T, 0.82f, 0f, 0.68f); });
            Letter('2', 0.64f, () => { Arc(0.32f, 0.695f, 0.31f, 0.305f, 160f, -38f); Slant(0.12f, 0.1f, 0.49f, 0.56f); Bar(0f, 0f, 0.64f, T); });
            Letter('3', 0.63f, () => { Arc(0.3f, 0.7225f, 0.29f, 0.2775f, 150f, -90f); Arc(0.3f, 0.3f, 0.33f, 0.3f, 90f, -150f); });
            Letter('4', 0.7f, () => { Bar(0.4f, 0f, 0.4f + T, 1f); Bar(0.02f, 0.2f, 0.7f, 0.2f + T); Slant(0.11f, 0.3f, 0.42f, 1f); });
            Letter('5', 0.63f, () => { Bar(0.06f, 1f - T, 0.59f, 1f); Bar(0.06f, 0.47f, 0.06f + T, 1f - T); Arc(0.3f, 0.325f, 0.33f, 0.325f, 128f, -150f); });
            Letter('6', 0.66f, () => { Arc(0.33f, 0.31f, 0.33f, 0.31f, 90f, 450f); Arc(0.42f, 0.34f, 0.42f, 0.66f, 185f, 74f); });
            Letter('7', 0.62f, () => { Bar(0f, 1f - T, 0.62f, 1f); Slant(0.22f, 0f, 0.525f, 0.9f); });
            Letter('8', 0.66f, () => { Arc(0.33f, 0.7325f, 0.285f, 0.2675f, 90f, 450f); Arc(0.33f, 0.295f, 0.33f, 0.295f, 90f, 450f); });
            Letter('9', 0.66f, () => { Arc(0.33f, 0.69f, 0.33f, 0.31f, 90f, 450f); Arc(0.24f, 0.66f, 0.42f, 0.66f, 5f, -106f); });

            Letter('–', 0.44f, () => Bar(0f, 0.38f, 0.44f, 0.38f + T * 0.9f));
            Letter('-', 0.3f, () => Bar(0f, 0.38f, 0.3f, 0.38f + T * 0.9f));
            Letter('\'', 0.15f, () => p.Four(0f, 1f, 0.15f, 1f, 0.115f, 0.68f, 0.035f, 0.68f));
            Letter('.', T, () => Bar(0f, 0f, T, T));
            Letter(',', T, () => p.Four(0f, T, T, T, 0.08f, -0.15f, -0.02f, -0.15f));
            Letter(':', T, () => { Bar(0f, 0f, T, T); Bar(0f, 0.52f, T, 0.52f + T); });
            Letter('/', 0.5f, () => Slant(0.09f, -0.05f, 0.41f, 1.05f));
            Letter('&', 0.84f, () => { Arc(0.33f, 0.755f, 0.24f, 0.245f, 90f, 450f); Arc(0.33f, 0.29f, 0.33f, 0.29f, 116f, 385f); Slant(0.73f, 0f, 0.24f, 0.62f); });
            return all;
        }

        /// <summary>Lays even strokes: bars, slanted strokes cut level at both ends, and arcs.</summary>
        private sealed class Pen
        {
            private readonly List<float> _points = new List<float>();
            private readonly List<int> _triangles = new List<int>();

            public Glyph Done(float width) => new Glyph { Points = _points.ToArray(), Triangles = _triangles.ToArray(), Width = width };

            private int Point(float x, float y)
            {
                _points.Add(x);
                _points.Add(y);
                return _points.Count / 2 - 1;
            }

            /// <summary>A four-sided piece; its corners in order, clockwise.</summary>
            public void Four(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
            {
                int s = Point(ax, ay);
                Point(bx, by);
                Point(cx, cy);
                Point(dx, dy);
                _triangles.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }

            public void Bar(float x0, float y0, float x1, float y1) => Four(x0, y1, x1, y1, x1, y0, x0, y0);

            /// <summary>A stroke from its foot (lower end) to its head, as wide as the others across.</summary>
            public void Slant(float footX, float footY, float headX, float headY)
            {
                float dx = headX - footX, dy = headY - footY;
                float half = T * 0.5f * (float)Math.Sqrt(dx * dx + dy * dy) / Math.Abs(dy);
                Four(headX - half, headY, headX + half, headY, footX + half, footY, footX - half, footY);
            }

            /// <summary>Part of an ellipse whose outer edge has the radii given, between two angles (degrees, 0 to the right, counter-clockwise).</summary>
            public void Arc(float cx, float cy, float rx, float ry, float from, float to)
            {
                int n = Math.Max(4, (int)Math.Ceiling(Math.Abs(to - from) / 18f));
                bool clockwise = to < from;
                int before = 0;
                for (int i = 0; i <= n; i++)
                {
                    double a = (from + (to - from) * i / n) * Math.PI / 180.0;
                    float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                    int at = Point(cx + rx * c, cy + ry * s);
                    Point(cx + (rx - T) * c, cy + (ry - T) * s);
                    if (i > 0)
                    {
                        // Outer edge, then inner; the order turns with the direction of the arc.
                        int[] q = clockwise ? new[] { before, at, at + 1, before, at + 1, before + 1 } : new[] { before, at + 1, at, before, before + 1, at + 1 };
                        _triangles.AddRange(q);
                    }
                    before = at;
                }
            }
        }
    }
}
