using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>How a planted crop looks: roots, greens and herbs; wheat and flax; maize and sunflowers; pumpkins and beans; flowers.</summary>
    public enum CropKind { Leafy, Grain, Tall, Vine, Flower }

    // What grows in beds, fields and pots: whole plots in one mesh of leaves and plain coloured blades.
    public static partial class TreeForge
    {
        /// <summary>
        /// Ripe plants on a plot of the given size, their feet on the ground around the origin. They stand
        /// <paramref name="squash"/> times lower than they are, for a view that stretches them as they grow.
        /// </summary>
        public static TreeModel Grow(CropKind kind, float width, float depth, float squash = 1f)
        {
            var t = new TreeModel();
            int seed = 12400 + (int)kind * 97;
            switch (kind)
            {
                case CropKind.Leafy: Rows(width, depth, 0.44f, 0.5f, seed, (p, n) => LeafyPlant(t.Crown, p, seed + n * 13)); break;
                case CropKind.Grain: Rows(width, depth, 0.1f, 0.155f, seed, (p, n) => GrainStalk(t.Crown, p, seed + n * 13)); break;
                case CropKind.Tall: Rows(width, depth, 0.36f, 0.5f, seed, (p, n) => MaizePlant(t.Crown, p, seed + n * 13)); break;
                case CropKind.Vine: Rows(width, depth, 0.62f, 0.5f, seed, (p, n) => PumpkinPlant(t.Crown, p, seed + n * 13, MathF.Min(0.46f, MathF.Min(width, depth) * 0.42f))); break;
                default: Rows(width, depth, 0.36f, 0.5f, seed, (p, n) => FlowerPlant(t.Crown, p, seed + n * 13, n)); break;
            }
            // Shades above were multiplied whole; how open a leaf lies ends at one.
            for (int i = 0; i < t.Crown.Colours.Count; i++)
            {
                Vector4 c = t.Crown.Colours[i];
                t.Crown.Colours[i] = new Vector4(c.X, c.Y, c.Z, Clamp01(c.W));
            }
            if (squash != 1f)
                for (int i = 0; i < t.Crown.Points.Count; i++)
                {
                    Vector3 p = t.Crown.Points[i], n = t.Crown.Normals[i];
                    t.Crown.Points[i] = new Vector3(p.X, p.Y / squash, p.Z);
                    t.Crown.Normals[i] = Unit(new Vector3(n.X, n.Y * squash, n.Z), Up);
                }
            t.Measure();
            return t;
        }

        /// <summary>Plants in rows along the plot, a little out of line, as many as fit; a pot holds one.</summary>
        private static void Rows(float width, float depth, float along, float across, int seed, Action<Vector3, int> plant)
        {
            const float rim = 0.3f;
            int columns = Math.Max(1, (int)MathF.Round((width - rim) / along) + 1), rows = Math.Max(1, (int)MathF.Round((depth - rim) / across) + 1);
            if (width - rim < along * 0.6f) columns = 1;
            if (depth - rim < across * 0.6f) rows = 1;
            // The soil is drawn up into two ridges.
            else if (across > 0.3f) rows = 2;
            // A pot is small enough for every kind of plant to close up in it.
            if (width < 0.7f && along < 0.2f) { columns = 4; along = 0.09f; }
            if (depth < 0.7f && across < 0.2f) { rows = 4; across = 0.09f; }
            float stepX = columns > 1 ? MathF.Min(along * 1.25f, (width - rim) / (columns - 1)) : 0f, stepZ = rows > 1 ? MathF.Min(across > 0.3f ? 0.5f : across * 1.25f, (depth - rim) / (rows - 1)) : 0f;
            int n = 0;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++, n++)
                    plant(new Vector3((c - (columns - 1) * 0.5f) * stepX + (Roll(seed, n, 1) - 0.5f) * along * 0.25f, 0f, (r - (rows - 1) * 0.5f) * stepZ + (Roll(seed, n, 2) - 0.5f) * across * 0.16f), n);
        }

        /// <summary>A blade of grass, a leaf of maize or a stalk: from <paramref name="foot"/> along <paramref name="way"/>, its tip bowed down by <paramref name="bow"/>.</summary>
        private static Vector3 Blade(TreeMesh m, Vector3 foot, Vector3 way, float bow, float half, float tipHalf, int pieces, Vector4 low, Vector4 high, float swing, float phase, Vector3? broad = null)
        {
            Vector3 side = Unit(broad ?? Vector3.Cross(way, Up), Vector3.UnitX);
            Vector3 At(float k) => foot + way * k - Up * (bow * k * k);
            int first = m.Points.Count;
            for (int i = 0; i <= pieces; i++)
            {
                float k = i / (float)pieces;
                // Widest a third of the way out, as leaves are.
                float w = tipHalf >= half ? half : k < 0.3f ? Mix(half * 0.55f, half, k / 0.3f) : Mix(half, tipHalf, (k - 0.3f) / 0.7f * ((k - 0.3f) / 0.7f));
                Vector3 along = Unit(At(MathF.Min(1f, k + 0.05f)) - At(MathF.Max(0f, k - 0.05f)), Up), face = Unit(Vector3.Cross(side, along), Up);
                if (face.Y < 0f) face = -face;
                Vector4 c = Vector4.Lerp(low, high, k);
                var sway = new Vector2(swing * (foot.Y > 0.05f ? 0.6f + 0.4f * k : k), phase);
                m.Add(At(k) - side * w, Unit(face - side * 0.35f, Up), c, Solid, sway);
                m.Add(At(k) + side * w, Unit(face + side * 0.35f, Up), c, Solid, sway);
            }
            for (int i = 0; i < pieces; i++)
            {
                int a = first + i * 2;
                Vector3 outward = m.Normals[a] + m.Normals[a + 1];
                m.Face(a, a + 1, a + 2, outward);
                m.Face(a + 1, a + 3, a + 2, outward);
            }
            return At(1f);
        }

        /// <summary>A fruit or an ear: a round body with ribs, long along <paramref name="axis"/>.</summary>
        private static void Fruit(TreeMesh m, Vector3 centre, Vector3 axis, float radius, float length, int sides, int rings, float ribs, Vector4 colour, Vector2 sway)
        {
            Vector3 right = Unit(Vector3.Cross(axis, new Vector3(0.31f, 0.17f, 0.93f)), Vector3.UnitX), front = Vector3.Cross(right, axis);
            int first = m.Points.Count;
            for (int r = 0; r <= rings; r++)
            {
                float a = r / (float)rings * MathF.PI, ring = MathF.Sin(a), up = -MathF.Cos(a);
                for (int s = 0; s <= sides; s++)
                {
                    float b = s % sides / (float)sides * 6.2831853f, rib = (s & 1) == 0 ? 1f : 1f - ribs;
                    Vector3 d = right * MathF.Cos(b) + front * MathF.Sin(b);
                    Vector4 c = colour * (rib * Mix(0.62f, 1.08f, 0.5f + 0.5f * (d * ring + axis * up).Y));
                    c.W = Mix(0.4f, 1f, 0.5f + 0.5f * (d * ring + axis * up).Y);
                    m.Add(centre + d * (radius * ring * rib) + axis * (length * 0.5f * up), Unit(d * ring + axis * up, Up), c, Solid, sway);
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = first + r * (sides + 1) + s, b = a + sides + 1;
                    Vector3 outward = m.Normals[a] + m.Normals[b + 1];
                    if (r > 0) m.Face(a, a + 1, b + 1, outward);
                    if (r < rings - 1) m.Face(a, b + 1, b, outward);
                }
        }

        private static void Sprig(TreeMesh m, int spray, Vector3 foot, Vector3 way, float size, float wide, Vector3 middle, float reach, float tall, Vector3 tone, float shade, float swing, float phase, bool mirror)
        {
            Vector3 side = Unit(Vector3.Cross(way, Up), Vector3.UnitX) * (size * wide);
            Card(m, spray, foot, way * size, side, 0.35f, 0.28f, 2, (p, n) => Unit((p - middle) * (0.6f / reach) + Up * 0.55f + n * 0.5f, Up),
                (p, w) => LeafShade(tone, Clamp01(0.12f + 0.4f * Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(middle.X, middle.Z)) / reach + 0.55f * (p.Y - middle.Y) / tall), shade), swing * 0.4f, swing, phase, mirror);
        }

        // Potatoes, beets, cabbages, herbs: a mound of leafy shoots, some with a small pale flower.
        private static void LeafyPlant(TreeMesh m, Vector3 at, int seed)
        {
            var tone = new Vector3(0.094f, 0.158f, 0.04f);
            float tall = Roll(seed, 0, 3, 0.36f, 0.46f);
            for (int i = 0; i < 17; i++)
            {
                float a = i * 2.39996f + Roll(seed, i, 4) * 0.6f, k = i / 16f, lift = Mix(0.12f, 1.9f, k * k);
                Vector3 way = Unit(Flat(a) + Up * lift, Up);
                Sprig(m, LeafAtlas.Shoot, at + Up * Mix(0.03f, tall * 0.42f, k) + Flat(a) * 0.015f, way, Mix(0.27f, 0.21f, k) * Roll(seed, i, 5, 0.85f, 1.15f), 0.46f, at, 0.26f, tall, tone, Roll(seed, i, 6, 0.86f, 1.14f), 0.012f + 0.01f * k, i, (i & 1) == 0);
            }
            if (Roll(seed, 1, 7) < 0.35f) return;
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f + Roll(seed, i, 8) * 2f;
                var green = new Vector4(0.14f, 0.2f, 0.07f, 0.8f);
                Vector3 top = Blade(m, at + Up * (tall * 0.5f), Flat(a) * 0.07f + Up * (tall * Roll(seed, i, 9, 0.36f, 0.5f)), 0f, 0.002f, 0.002f, 1, green, green, 0.024f, i, Flat(a + 1f));
                Bloom(m, top, Unit(Flat(a) * 0.5f + Up, Up), 0.019f, 5, new Vector4(0.72f, 0.68f, 0.78f, 1f), new Vector4(0.72f, 0.5f, 0.06f, 1f), new Vector2(0.024f, i));
            }
        }

        // One stalk with its leaves and a full, bowed ear.
        private static void GrainStalk(TreeMesh m, Vector3 at, int seed)
        {
            float tall = Roll(seed, 0, 3, 0.6f, 0.74f), a = Roll(seed, 0, 4) * 6.283f, ripe = Roll(seed, 0, 5, 0.82f, 1.14f), phase = at.X * 2.4f + at.Z * 1.7f;
            var low = new Vector4(0.2f * ripe, 0.2f * ripe, 0.07f * ripe, 0.3f);
            var straw = new Vector4(0.5f * ripe, 0.36f * ripe, 0.13f * ripe, 0.95f);
            Vector3 way = Up * tall + Flat(a) * (tall * Roll(seed, 0, 6, 0.02f, 0.14f));
            Vector3 top = Blade(m, at, way, 0.01f, 0.0034f, 0.0034f, 2, low, straw, 0.05f, phase, Flat(a + 1.2f));
            for (int i = 0; i < 3; i++)
            {
                float b = a + i * 2.2f + Roll(seed, i, 7), k = Mix(0.12f, 0.62f, (i + Roll(seed, i, 8)) / 3f), l = Roll(seed, i, 9, 0.17f, 0.28f);
                Blade(m, at + way * k, Unit(Flat(b) * 0.75f + Up, Up) * l, l * Roll(seed, i, 10, 0.3f, 1f), 0.0065f, 0.0008f, 2, Vector4.Lerp(low, straw, k), Vector4.Lerp(low, straw, k + 0.35f), 0.05f * k, phase);
            }
            Vector3 hang = Unit(way + Flat(a) * (tall * 0.45f), Up);
            float ear = Roll(seed, 0, 11, 0.075f, 0.1f);
            Fruit(m, top + hang * (ear * 0.45f), hang, 0.0085f, ear, 4, 3, 0f, new Vector4(0.62f * ripe, 0.43f * ripe, 0.15f * ripe, 1f), new Vector2(0.052f, phase));
            // The beard.
            for (int i = 0; i < 3; i++) Blade(m, top + hang * (ear * (0.45f + 0.18f * i)), Unit(hang + Flat(a + i * 1.7f) * 0.3f, Up) * 0.07f, 0.004f, 0.0014f, 0.0004f, 1, straw, straw * 1.1f, 0.054f, phase);
        }

        // Maize: a stout stalk, long arching leaves on alternate sides, cobs and a tassel.
        private static void MaizePlant(TreeMesh m, Vector3 at, int seed)
        {
            float tall = Roll(seed, 0, 3, 1.12f, 1.36f), a = Roll(seed, 0, 4) * 6.283f, phase = seed;
            var stalk = new Vector4(0.17f, 0.22f, 0.06f, 0.55f);
            var leaf = new Vector4(0.086f, 0.15f, 0.034f, 0.6f);
            var bright = new Vector4(0.17f, 0.25f, 0.058f, 1f);
            Vector3 way = Up * tall + Flat(a + 0.8f) * (tall * 0.05f);
            Vector2 Bend(float k) => new Vector2(0.06f * k * k, phase);
            var path = new[] { at - Up * 0.03f, at + way * 0.5f, at + way };
            Stalk(m, path, new[] { 0.0145f, 0.012f, 0.006f }, 6, stalk, stalk * 1.15f, Bend);
            for (int i = 0; i < 9; i++)
            {
                float k = Mix(0.1f, 0.9f, i / 8f), b = a + (i & 1) * MathF.PI + (Roll(seed, i, 5) - 0.5f) * 0.9f, l = Mix(0.42f, 0.62f, 1f - MathF.Abs(k - 0.5f) * 1.6f) * Roll(seed, i, 6, 0.88f, 1.12f), shade = Roll(seed, i, 7, 0.84f, 1.14f);
                Vector4 dull = leaf * shade, light = Vector4.Lerp(leaf, bright, 0.4f + 0.6f * k) * shade;
                dull.W = 0.35f + 0.4f * k;
                light.W = 1f;
                // The lowest have dried.
                if (i < 2) { dull = new Vector4(0.3f, 0.22f, 0.09f, 0.4f) * shade; light = new Vector4(0.42f, 0.31f, 0.14f, 0.7f) * shade; }
                Blade(m, at + way * k, Unit(Flat(b) + Up * Roll(seed, i, 8, 0.75f, 1.35f), Up) * l, l * Roll(seed, i, 9, 0.75f, 1.15f), 0.03f, 0.002f, 6, dull, light, 0.06f * k + 0.02f, phase + i);
            }
            for (int i = 0; i < 2; i++)
            {
                float k = 0.46f + 0.13f * i, b = a + i * MathF.PI + 0.3f;
                Vector3 up = Unit(Up + Flat(b) * 0.42f, Up);
                Fruit(m, at + way * k + Flat(b) * 0.032f + up * 0.075f, up, 0.021f, 0.19f, 7, 5, 0.06f, new Vector4(0.21f, 0.27f, 0.075f, 1f), Bend(k));
                for (int j = 0; j < 4; j++) Blade(m, at + way * k + Flat(b) * 0.032f + up * 0.165f, Unit(up + Flat(j * 1.6f) * 0.5f, Up) * 0.05f, 0.03f, 0.002f, 0.0008f, 2, new Vector4(0.34f, 0.17f, 0.07f, 1f), new Vector4(0.24f, 0.1f, 0.04f, 1f), Bend(k).X, phase);
            }
            for (int i = 0; i < 9; i++)
                Blade(m, at + way * (0.97f + 0.004f * i), Unit(Up * 1.5f + Flat(i * 2.4f) * Roll(seed, i, 11, 0.3f, 0.95f), Up) * Roll(seed, i, 12, 0.12f, 0.2f), 0.03f, 0.0035f, 0.0015f, 2, new Vector4(0.42f, 0.32f, 0.12f, 1f), new Vector4(0.54f, 0.4f, 0.17f, 1f), 0.066f, phase);
        }

        /// <summary>A round stalk in plain colour.</summary>
        private static void Stalk(TreeMesh m, IList<Vector3> path, IList<float> girth, int sides, Vector4 low, Vector4 high, Func<float, Vector2> sway)
        {
            int rows = path.Count, first = m.Points.Count;
            Vector3 way = Unit(path[rows - 1] - path[0], Up), right = Unit(Vector3.Cross(way, new Vector3(0.31f, 0.17f, 0.93f)), Vector3.UnitX), front = Vector3.Cross(right, way);
            for (int r = 0; r < rows; r++)
                for (int s = 0; s < sides; s++)
                {
                    float a = s * 6.2831853f / sides, k = r / (rows - 1f);
                    Vector3 d = right * MathF.Cos(a) + front * MathF.Sin(a);
                    m.Add(path[r] + d * girth[r], d, Vector4.Lerp(low, high, k), Solid, sway(k));
                }
            for (int r = 0; r < rows - 1; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = first + r * sides + s, b = first + r * sides + (s + 1) % sides;
                    m.Face(a, b, a + sides, m.Normals[a] + m.Normals[b]);
                    m.Face(b, b + sides, a + sides, m.Normals[a] + m.Normals[b]);
                }
        }

        // Pumpkins, melons, cucumbers, tomatoes: vines over the ground, leaves on upright stalks, fruit among them.
        private static void PumpkinPlant(TreeMesh m, Vector3 at, int seed, float reach)
        {
            var tone = new Vector3(0.088f, 0.146f, 0.036f);
            var stem = new Vector4(0.15f, 0.2f, 0.06f, 0.5f);
            int fruits = 0;
            for (int i = 0; i < 24; i++)
            {
                float a = i * 2.39996f, r = reach * MathF.Sqrt((i + 0.5f) / 24f), high = Roll(seed, i, 3, 0.07f, 0.2f) * (1.15f - 0.4f * r / reach), b = a + (Roll(seed, i, 4) - 0.5f) * 1.6f, size = Roll(seed, i, 5, 0.15f, 0.23f);
                Vector3 foot = at + Flat(a) * (r * 0.82f), top = at + Flat(a) * r + Up * high;
                Blade(m, foot, top - foot, 0f, 0.0035f, 0.0035f, 1, stem, stem, 0.008f, i, Flat(a + 1.4f));
                // The leaf lies nearly flat on its stalk, hanging a little at its rim.
                Leaf(m, top, Unit(Flat(b) + Up * Roll(seed, i, 6, -0.15f, 0.3f), Up), size, tone * Roll(seed, i, 7, 0.82f, 1.18f), 0.35f + 0.65f * high / 0.23f, new Vector2(0.012f, i));
                if (i % 11 != 5 || fruits >= 2) continue;
                fruits++;
                float big = reach > 0.35f ? Roll(seed, i, 8, 0.085f, 0.115f) : 0.055f;
                Vector3 lie = at + Flat(a + 0.35f) * (r * 1.02f);
                Fruit(m, lie + Up * (big * 0.74f), Unit(Up + Flat(b) * 0.25f, Up), big, big * 1.55f, 12, 5, 0.09f, new Vector4(0.66f, 0.2f, 0.028f, 1f) * Roll(seed, i, 9, 0.8f, 1.1f), Vector2.Zero);
                Blade(m, lie + Up * (big * 1.42f), Up * 0.035f + Flat(b) * 0.02f, 0f, 0.006f, 0.004f, 1, stem, stem, 0f, i, Flat(b + 1f));
            }
        }

        /// <summary>One broad leaf with five lobes, folded along its middle: the leaf of a pumpkin or a marrow.</summary>
        private static void Leaf(TreeMesh m, Vector3 stalk, Vector3 way, float size, Vector3 tone, float open, Vector2 sway)
        {
            Vector3 side = Unit(Vector3.Cross(Up, way), Vector3.UnitX), over = Unit(Vector3.Cross(way, side), Up);
            if (over.Y < 0f) over = -over;
            int first = m.Points.Count;
            Vector4 Colour(float k) => new Vector4(tone.X * k, tone.Y * k, tone.Z * k * 0.95f, Clamp01(open));
            m.Add(stalk, over, Colour(1.35f * Mix(0.7f, 1.05f, open)), Solid, sway);
            const int rim = 15;
            for (int i = 0; i <= rim; i++)
            {
                // Five lobes, a notch at the stalk.
                float a = Mix(-2.75f, 2.75f, i / (float)rim), lobe = 0.80f + 0.2f * MathF.Cos(a * 5.7f), l = size * 0.55f * lobe * (MathF.Abs(a) > 2.5f ? 0.72f : 1f) * (1f + 0.22f * MathF.Cos(a));
                Vector3 d = way * MathF.Cos(a) + side * MathF.Sin(a);
                float hang = 0.18f * l * (1f + 0.7f * MathF.Cos(a * 5.7f));
                m.Add(stalk + d * l - over * hang + over * (MathF.Abs(MathF.Sin(a)) * 0.12f * l), Unit(over + d * 0.42f, Up), Colour((i % 3 == 1 ? 1.08f : 0.8f) * Mix(0.7f, 1.05f, open)), Solid, sway);
            }
            for (int i = 0; i < rim; i++) m.Face(first, first + 1 + i, first + 2 + i, over);
        }

        /// <summary>A flower: petals round a middle.</summary>
        private static void Bloom(TreeMesh m, Vector3 at, Vector3 up, float size, int petals, Vector4 colour, Vector4 eye, Vector2 sway)
        {
            Vector3 right = Unit(Vector3.Cross(up, new Vector3(0.31f, 0.17f, 0.93f)), Vector3.UnitX), front = Vector3.Cross(right, up);
            for (int i = 0; i < petals; i++)
            {
                float a = i * 6.2831853f / petals, h = 0.62f * MathF.PI / petals;
                Vector3 Dir(float b) => right * MathF.Cos(b) + front * MathF.Sin(b);
                Vector3 n = Unit(up + Dir(a) * 0.25f, Up);
                int first = m.Points.Count;
                m.Add(at, up, colour * 0.6f, Solid, sway);
                m.Add(at + Dir(a - h) * (size * 0.72f) + up * (size * 0.16f), n, colour * 0.9f, Solid, sway);
                m.Add(at + Dir(a) * size + up * (size * 0.08f), n, colour, Solid, sway);
                m.Add(at + Dir(a + h) * (size * 0.72f) + up * (size * 0.16f), n, colour * 0.9f, Solid, sway);
                m.Face(first, first + 1, first + 2, up);
                m.Face(first, first + 2, first + 3, up);
            }
            Fruit(m, at + up * (size * 0.1f), up, size * 0.3f, size * 0.32f, 5, 2, 0f, eye, sway);
        }

        // Marigolds, poppies, lavender, chamomile: a low clump of leaves under a dozen blooms.
        private static void FlowerPlant(TreeMesh m, Vector3 at, int seed, int n)
        {
            var tone = new Vector3(0.09f, 0.142f, 0.052f);
            for (int i = 0; i < 11; i++)
            {
                float a = i * 2.39996f + Roll(seed, i, 4), k = i / 10f;
                Sprig(m, LeafAtlas.Shoot, at + Up * 0.02f, Unit(Flat(a) + Up * Mix(0.35f, 2.2f, k), Up), Mix(0.19f, 0.24f, k) * Roll(seed, i, 5, 0.85f, 1.15f), 0.42f, at, 0.2f, 0.26f, tone, Roll(seed, i, 6, 0.85f, 1.15f), 0.012f, i, (i & 1) == 0);
            }
            Vector4 colour = (n % 4) switch
            {
                0 => new Vector4(0.78f, 0.27f, 0.02f, 1f),
                1 => new Vector4(0.62f, 0.05f, 0.035f, 1f),
                2 => new Vector4(0.8f, 0.78f, 0.72f, 1f),
                _ => new Vector4(0.3f, 0.2f, 0.58f, 1f)
            };
            var eye = n % 4 == 1 ? new Vector4(0.03f, 0.025f, 0.03f, 1f) : new Vector4(0.7f, 0.42f, 0.03f, 1f);
            var green = new Vector4(0.12f, 0.18f, 0.06f, 0.7f);
            for (int i = 0; i < 11; i++)
            {
                float a = i * 2.39996f + 0.7f, r = 0.17f * MathF.Sqrt((i + 0.5f) / 11f), tall = Roll(seed, i, 7, 0.27f, 0.4f) * (1.1f - r);
                Vector3 way = Up * tall + Flat(a) * r;
                Vector3 top = Blade(m, at + Up * 0.03f, way, 0f, 0.0024f, 0.0024f, 2, green, green, 0.03f, i, Flat(a + 1f));
                Bloom(m, top, Unit(Up + Flat(a) * Roll(seed, i, 8, 0.15f, 0.8f), Up), Roll(seed, i, 9, 0.026f, 0.036f), n % 4 == 2 ? 11 : 7, colour * Roll(seed, i, 10, 0.8f, 1.15f), eye, new Vector2(0.03f, i));
            }
        }
    }
}
