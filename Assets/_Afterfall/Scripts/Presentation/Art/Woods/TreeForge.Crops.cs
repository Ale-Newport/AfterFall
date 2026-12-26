using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>How a planted crop looks: roots, greens and herbs; wheat and flax; maize and sunflowers; pumpkins and beans; flowers.</summary>
    public enum CropKind { Leafy, Grain, Tall, Vine, Flower }

    /// <summary>How far a crop has come: just up, half grown, full grown and green, turning, ready to be harvested.</summary>
    public enum CropStage { Sprout, Young, Green, Turning, Ripe }

    // What grows in beds, fields and pots: whole plots in one mesh of leaves and plain coloured blades.
    public static partial class TreeForge
    {
        public const int CropStages = 5, CropLevels = 2;

        /// <summary>One plant's share of the numbers its kind is drawn with.</summary>
        private struct Growing
        {
            /// <summary>Its size, 1 when it is full grown, and how ripe it is.</summary>
            public float Size, Ripe;
            /// <summary>Whether it is seen from across the farm.</summary>
            public bool Far;
        }

        /// <summary>The plants of a plot of the given size at one stage, their feet on the ground around the origin; level 1 is for seeing them from afar.</summary>
        public static TreeModel Grow(CropKind kind, float width, float depth, CropStage stage = CropStage.Ripe, int level = 0)
        {
            var t = new TreeModel();
            int seed = 12400 + (int)kind * 97;
            var g = new Growing { Size = stage == CropStage.Sprout ? 0.2f : stage == CropStage.Young ? 0.55f : 1f, Ripe = stage == CropStage.Ripe ? 1f : stage == CropStage.Turning ? 0.5f : 0f, Far = level > 0 };
            switch (kind)
            {
                case CropKind.Leafy: Rows(width, depth, 0.4f, 0.5f, seed, (p, n) => LeafyPlant(t.Crown, p, seed + n * 13, g)); break;
                case CropKind.Grain:
                    // A tuft is broad at the foot, and the soil slopes away at its edge: it needs more room than one stalk.
                    if (g.Far) Rows(width, depth, 0.3f, 0.28f, seed, (p, n) => GrainTuft(t.Crown, p, seed + n * 13, g), 0.7f);
                    else Rows(width, depth, 0.16f, 0.2f, seed, (p, n) => GrainTuft(t.Crown, p, seed + n * 13, g), 0.7f);
                    break;
                case CropKind.Tall: Rows(width, depth, 0.32f, 0.5f, seed, (p, n) => MaizePlant(t.Crown, p, seed + n * 13, g)); break;
                case CropKind.Vine: Vines(t.Crown, width, depth, seed, g); break;
                default: Rows(width, depth, 0.33f, 0.5f, seed, (p, n) => FlowerPlant(t.Crown, p, seed + n * 13, n, g)); break;
            }
            // Shades above were multiplied whole; how open a leaf lies ends at one.
            for (int i = 0; i < t.Crown.Colours.Count; i++)
            {
                Vector4 c = t.Crown.Colours[i];
                t.Crown.Colours[i] = new Vector4(c.X, c.Y, c.Z, Clamp01(c.W));
            }
            t.Measure();
            return t;
        }

        /// <summary>
        /// Plants in rows along the plot, a little out of line, as many as fit; a pot holds one. Half of <paramref name="rim"/>
        /// stays free at every edge of a plot.
        /// </summary>
        private static void Rows(float width, float depth, float along, float across, int seed, Action<Vector3, int> plant, float rim = 0.3f)
        {
            if (MathF.Min(width, depth) < 0.8f) rim = 0.3f;
            int columns = Math.Max(1, (int)MathF.Round((width - rim) / along) + 1), rows = Math.Max(1, (int)MathF.Round((depth - rim) / across) + 1);
            if (width - rim < along * 0.6f) columns = 1;
            if (depth - rim < across * 0.6f) rows = 1;
            // The soil is drawn up into two ridges.
            else if (across > 0.3f) rows = 2;
            // A pot is small enough for every kind of plant to close up in it.
            if (width < 0.7f && along < 0.32f) { columns = 3; along = 0.12f; }
            if (depth < 0.7f && across < 0.32f) { rows = 3; across = 0.12f; }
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
        private static void LeafyPlant(TreeMesh m, Vector3 at, int seed, Growing g)
        {
            // The leaves of a crop that is ready pale and hang.
            var tone = Vector3.Lerp(new Vector3(0.088f, 0.152f, 0.038f), new Vector3(0.15f, 0.17f, 0.045f), 0.55f * g.Ripe);
            float tall = Roll(seed, 0, 3, 0.4f, 0.5f) * g.Size, wide = 0.29f * g.Size;
            int shoots = g.Size < 0.3f ? 4 : g.Size < 0.8f ? 11 : 19;
            if (g.Far) shoots = Math.Max(3, shoots * 2 / 5);
            float grown = (g.Far ? 1.5f : 1f) * (g.Size < 0.3f ? 0.36f : g.Size < 0.8f ? 0.75f : 1f);
            for (int i = 0; i < shoots; i++)
            {
                float a = i * 2.39996f + Roll(seed, i, 4) * 0.6f, k = i / (shoots - 1f), lift = Mix(0.12f, 1.9f, k * k) * (1f - 0.35f * g.Ripe);
                Vector3 way = Unit(Flat(a) + Up * lift, Up);
                Sprig(m, i % 3 == 2 ? 0 : LeafAtlas.Shoot, at + Up * Mix(0.03f * g.Size, tall * 0.42f, k) + Flat(a) * 0.015f, way, Mix(0.3f, 0.23f, k) * Roll(seed, i, 5, 0.85f, 1.15f) * grown, 0.47f, at, wide, tall, tone, Roll(seed, i, 6, 0.84f, 1.16f), 0.012f + 0.01f * k, i, (i & 1) == 0);
            }
            if (g.Size < 1f || g.Ripe > 0.6f || g.Far || Roll(seed, 1, 7) < 0.35f) return;
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.7f + Roll(seed, i, 8) * 2f;
                var green = new Vector4(0.14f, 0.2f, 0.07f, 0.8f);
                Vector3 top = Blade(m, at + Up * (tall * 0.6f), Flat(a) * 0.09f + Up * (tall * Roll(seed, i, 9, 0.28f, 0.42f)), 0f, 0.002f, 0.002f, 1, green, green, 0.024f, i, Flat(a + 1f));
                Bloom(m, top, Unit(Flat(a) * 0.5f + Up, Up), 0.02f, 5, new Vector4(0.72f, 0.68f, 0.78f, 1f), new Vector4(0.72f, 0.5f, 0.06f, 1f), new Vector2(0.024f, i), 1f);
            }
        }

        // A handful of wheat: grass at first, then stalks close together whose ears turn from green to gold.
        private static void GrainTuft(TreeMesh m, Vector3 at, int seed, Growing g)
        {
            float phase = at.X * 2.4f + at.Z * 1.7f, wide = g.Far ? 1.7f : 1f, dry = Clamp01(g.Ripe * MathF.Sqrt(g.Ripe) * Roll(seed, 0, 5, 0.86f, 1.18f));
            bool grass = g.Size < 0.8f;
            int cards = g.Far ? 1 : grass ? 2 : 3;
            for (int i = 0; i < cards; i++)
            {
                float a = Roll(seed, i, 4) * 3.14159f + i * 1.05f, tall = grass ? (g.Size < 0.3f ? 0.15f : 0.46f) * Roll(seed, i, 3, 0.8f, 1.15f) : Roll(seed, i, 3, 0.72f, 0.9f), half = grass ? (g.Size < 0.3f ? 0.07f : 0.17f) : 0.2f, shade = Roll(seed, i, 6, 0.84f, 1.14f);
                Vector3 foot = at + Flat(a) * (0.05f * i), lean = Flat(a + 1.5708f) * (tall * Roll(seed, i, 7, -0.16f, 0.16f)) + Flat(0.6f) * (tall * 0.07f);
                Vector4 Shade(Vector3 p, float w)
                {
                    // Dark and green down in the crop, light and dry where the ears are.
                    float up = p.Y / 0.85f, straw = Clamp01(dry * 1.5f - 0.45f * (1f - up));
                    var green = Vector3.Lerp(new Vector3(0.05f, 0.085f, 0.024f), new Vector3(0.12f, 0.19f, 0.05f), grass ? Clamp01(p.Y / tall) * 0.85f + 0.1f : up);
                    var gold = Vector3.Lerp(new Vector3(0.2f, 0.145f, 0.055f), new Vector3(0.5f, 0.335f, 0.115f), up);
                    Vector3 c = Vector3.Lerp(green, gold, straw) * shade;
                    return new Vector4(c.X, c.Y, c.Z, Mix(0.25f, 1f, Clamp01(grass ? 0.4f + p.Y / tall : up * 1.15f)));
                }
                Card(m, grass ? LeafAtlas.Tuft : LeafAtlas.Sheaf, foot - Up * 0.01f, Up * tall + lean, Flat(a) * (half * wide), g.Far ? 0f : 0.3f, 0f, g.Far ? 1 : 2, (p, n) => Unit(Up * 0.8f + n * 0.45f + (p - at) * 0.8f, Up), Shade, 0.002f, 0.06f * tall, phase, (i & 1) == 0);
            }
        }

        // Maize: a stout stalk, long arching leaves on alternate sides, cobs and a tassel.
        private static void MaizePlant(TreeMesh m, Vector3 at, int seed, Growing g)
        {
            bool young = g.Size < 0.8f;
            float tall = Roll(seed, 0, 3, 1.5f, 1.85f) * (g.Size < 0.3f ? 0.09f : young ? 0.45f : 1f), a = Roll(seed, 0, 4) * 6.283f, phase = seed, dry = 0.75f * g.Ripe;
            var stalk = Vector4.Lerp(new Vector4(0.15f, 0.2f, 0.055f, 0.55f), new Vector4(0.36f, 0.28f, 0.11f, 0.55f), dry);
            var leaf = new Vector4(0.07f, 0.13f, 0.03f, 0.6f);
            var bright = new Vector4(0.145f, 0.225f, 0.052f, 1f);
            Vector3 way = Up * tall + Flat(a + 0.8f) * (tall * 0.05f);
            Vector2 Bend(float k) => new Vector2(0.075f * g.Size * k * k, phase);
            float thick = young ? 0.5f : 1f;
            if (g.Size > 0.3f)
                Stalk(m, new[] { at - Up * 0.03f, at + way * 0.5f, at + way }, new[] { 0.0145f * thick, 0.012f * thick, 0.0055f * thick }, g.Far ? 3 : 7, stalk, stalk * 1.15f, Bend);
            int leaves = g.Size < 0.3f ? 4 : young || g.Far ? 7 : 10;
            for (int i = 0; i < leaves; i++)
            {
                float k = Mix(0.1f, 0.92f, i / (leaves - 1f)), b = a + (i & 1) * MathF.PI + (Roll(seed, i, 5) - 0.5f) * 0.9f, shade = Roll(seed, i, 7, 0.82f, 1.16f);
                float l = Mix(0.45f, 0.78f, 1f - MathF.Abs(k - 0.45f) * 1.5f) * Roll(seed, i, 6, 0.86f, 1.14f) * (g.Size < 0.3f ? 0.2f : young ? 0.62f : 1f), half = (g.Size < 0.3f ? 0.011f : young ? 0.026f : 0.041f) * (g.Far ? 1.35f : 1f);
                // They dry from below.
                float gone = Clamp01((young ? 0f : i < 2 ? 1f : 0f) + g.Ripe * Mix(1.7f, 0.25f, k) * Roll(seed, i, 13, 0.5f, 1.2f));
                Vector4 dull = Vector4.Lerp(leaf, new Vector4(0.27f, 0.2f, 0.085f, 0.5f), gone) * shade, light = Vector4.Lerp(Vector4.Lerp(leaf, bright, 0.4f + 0.6f * k), new Vector4(0.42f, 0.31f, 0.14f, 1f), gone) * shade;
                dull.W = 0.35f + 0.4f * k;
                light.W = 1f;
                float lift = Roll(seed, i, 8, 0.8f, 1.5f) * (1f - 0.45f * gone);
                BroadBlade(m, at + way * k + Flat(b) * (0.012f * thick), Unit(Flat(b) + Up * lift, Up) * l, l * Roll(seed, i, 9, 0.75f, 1.15f), half, g.Far ? 3 : 6, dull, light, 0.07f * g.Size * k + 0.02f * g.Size, phase + i, !g.Far, Roll(seed, i, 14, -0.5f, 0.5f));
            }
            if (young) return;
            for (int i = 0; i < 2; i++)
            {
                float k = 0.4f + 0.12f * i, b = a + i * MathF.PI + 0.3f;
                Vector3 up = Unit(Up + Flat(b) * (0.42f + 0.3f * g.Ripe), Up), foot = at + way * k + Flat(b) * 0.026f;
                var husk = Vector4.Lerp(new Vector4(0.16f, 0.225f, 0.065f, 1f), new Vector4(0.52f, 0.41f, 0.2f, 1f), g.Ripe);
                if (g.Ripe > 0.9f && !g.Far && i == 0)
                {
                    // The husk has opened round the golden cob.
                    Cob(m, foot + up * 0.12f, up, 0.0245f, 0.2f, new Vector4(0.68f, 0.4f, 0.05f, 1f), Bend(k));
                    for (int j = 0; j < 5; j++) BroadBlade(m, foot, Unit(up + Flat(b + j * 1.2566f) * 0.34f, Up) * 0.2f, 0.05f, 0.028f, 3, husk * 0.8f, husk * 1.05f, Bend(k).X, phase, true, 0f);
                }
                else Fruit(m, foot + up * 0.105f, up, 0.027f, 0.24f, g.Far ? 4 : 8, g.Far ? 3 : 6, 0.05f, husk, Bend(k));
                if (g.Far) continue;
                var silk = Vector4.Lerp(new Vector4(0.46f, 0.36f, 0.14f, 1f), new Vector4(0.16f, 0.07f, 0.03f, 1f), Clamp01(g.Ripe * 2f));
                for (int j = 0; j < 7; j++) Blade(m, foot + up * 0.212f, Unit(up + Flat(j * 0.9f) * 0.6f, Up) * Roll(seed, i * 9 + j, 15, 0.045f, 0.075f), 0.04f, 0.0016f, 0.0007f, 2, silk, silk * 0.8f, Bend(k).X, phase, null);
            }
            var tassel = Vector4.Lerp(new Vector4(0.36f, 0.33f, 0.11f, 1f), new Vector4(0.46f, 0.33f, 0.14f, 1f), g.Ripe);
            for (int i = 0; i < (g.Far ? 4 : 10); i++)
                Blade(m, at + way * (0.96f + 0.004f * i), Unit(Up * 1.5f + Flat(i * 2.4f) * Roll(seed, i, 11, 0.2f, 0.95f), Up) * Roll(seed, i, 12, 0.14f, 0.25f), 0.035f, g.Far ? 0.008f : 0.0042f, 0.002f, 2, tassel * 0.85f, tassel * 1.15f, 0.08f, phase);
        }

        /// <summary>A broad leaf with a groove along its middle and a wave in its rim; <paramref name="turn"/> twists it towards its tip.</summary>
        private static void BroadBlade(TreeMesh m, Vector3 foot, Vector3 way, float bow, float half, int pieces, Vector4 low, Vector4 high, float swing, float phase, bool groove, float turn)
        {
            Vector3 side = Unit(Vector3.Cross(way, Up), Vector3.UnitX);
            // What hangs down to the ground lies on it.
            Vector3 At(float k)
            {
                Vector3 p = foot + way * k - Up * (bow * k * k);
                return new Vector3(p.X, MathF.Max(p.Y, 0.012f + 0.01f * k), p.Z);
            }
            int first = m.Points.Count, across = groove ? 3 : 2;
            for (int i = 0; i <= pieces; i++)
            {
                float k = i / (float)pieces, w = half * (k < 0.25f ? Mix(0.5f, 1f, k / 0.25f) : MathF.Pow(MathF.Max(0.0004f, 1f - (k - 0.25f) / 0.75f), 0.62f));
                Vector3 along = Unit(At(MathF.Min(1f, k + 0.05f)) - At(MathF.Max(0f, k - 0.05f)), Up), face = Unit(Vector3.Cross(side, along), Up);
                if (face.Y < 0f) face = -face;
                Vector3 span = Unit(side + face * (turn * k * k), side);
                face = Unit(face - side * (turn * k * k), Up);
                Vector4 c = Vector4.Lerp(low, high, k);
                var sway = new Vector2(swing * (0.5f + 0.5f * k), phase);
                for (int s = 0; s < across; s++)
                {
                    float x = groove ? s - 1f : s * 2f - 1f, wave = groove ? 0.16f * w * MathF.Sin(k * 17f + x * 1.3f + phase) * MathF.Abs(x) : 0f;
                    bool rib = groove && s == 1;
                    m.Add(At(k) + span * (w * x) + face * (rib ? -0.24f * w : wave), Unit(face - span * (x * (groove ? -0.3f : 0.35f)), Up), rib ? new Vector4(c.X * 1.35f, c.Y * 1.28f, c.Z * 1.3f, c.W) : c, Solid, sway);
                }
            }
            for (int i = 0; i < pieces; i++)
                for (int s = 0; s < across - 1; s++)
                {
                    int a = first + i * across + s;
                    Vector3 outward = m.Normals[a] + m.Normals[a + 1];
                    m.Face(a, a + 1, a + across, outward);
                    m.Face(a + 1, a + across + 1, a + across, outward);
                }
        }

        /// <summary>A cob of maize: rows of grains.</summary>
        private static void Cob(TreeMesh m, Vector3 centre, Vector3 axis, float radius, float length, Vector4 colour, Vector2 sway)
        {
            const int sides = 10, rings = 11;
            Vector3 right = Unit(Vector3.Cross(axis, new Vector3(0.31f, 0.17f, 0.93f)), Vector3.UnitX), front = Vector3.Cross(right, axis);
            int first = m.Points.Count;
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float k = r / (float)rings, b = s % sides / (float)sides * 6.2831853f, grain = ((r + s) & 1) == 0 ? 1f : 0.9f, w = radius * MathF.Pow(MathF.Max(0f, 1f - MathF.Pow(k, 3.2f)), 0.6f) * (0.85f + 0.15f * MathF.Min(1f, k * 5f));
                    Vector3 d = right * MathF.Cos(b) + front * MathF.Sin(b);
                    Vector4 c = colour * (grain * grain * grain * Mix(0.8f, 1.1f, 0.5f + 0.5f * d.Y));
                    c.W = 1f;
                    m.Add(centre + d * (w * grain) + axis * ((k - 0.5f) * length), Unit(d + axis * (0.5f * k * k), Up), c, Solid, sway);
                }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = first + r * (sides + 1) + s, b = a + sides + 1;
                    Vector3 outward = m.Normals[a] + m.Normals[b + 1];
                    m.Face(a, a + 1, b + 1, outward);
                    if (r < rings - 1) m.Face(a, b + 1, b, outward);
                }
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
        private static void Vines(TreeMesh m, float width, float depth, int seed, Growing g)
        {
            var tone = Vector3.Lerp(new Vector3(0.074f, 0.128f, 0.034f), new Vector3(0.13f, 0.14f, 0.045f), 0.6f * g.Ripe);
            var stem = Vector4.Lerp(new Vector4(0.13f, 0.18f, 0.055f, 0.5f), new Vector4(0.24f, 0.19f, 0.08f, 0.5f), 0.6f * g.Ripe);
            bool pot = MathF.Min(width, depth) < 0.8f;
            // The fruit first, apart from each other; the leaves then keep clear of it.
            var fruit = new List<(Vector3 At, float Big)>();
            if (g.Size >= 1f)
            {
                int most = pot ? MathF.Max(width, depth) < 0.8f ? 1 : 2 : Math.Max(2, (int)(width * depth * 1.9f));
                for (int i = 0; i < 60 && fruit.Count < most; i++)
                {
                    float big = (pot ? 0.075f : Roll(seed, i, 31, 0.115f, 0.165f)) * Mix(0.5f, 1f, MathF.Min(1f, g.Ripe * 1.4f));
                    var at = new Vector3((Roll(seed, i, 32) - 0.5f) * MathF.Max(0f, width - 0.36f), 0f, (Roll(seed, i, 33) - 0.5f) * MathF.Max(0f, depth - 0.36f));
                    bool free = true;
                    foreach ((Vector3 other, float size) in fruit) free &= Vector3.Distance(other, at) > size + big + 0.12f;
                    if (free) fruit.Add((at, big));
                }
            }
            // Leaves in a loose net over the plot: small ones round each root at first, then everywhere.
            float gap = g.Size < 0.3f ? 0.5f : pot ? 0.13f : g.Size < 0.8f ? 0.2f : g.Far ? 0.24f : 0.165f;
            int columns = Math.Max(1, (int)MathF.Round((width - 0.1f) / gap)), rows = Math.Max(1, (int)MathF.Round((depth - 0.1f) / gap)), n = 0;
            if (g.Size < 0.3f) rows = pot ? 1 : 2;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int leaves = g.Size < 0.3f ? 3 : 1;
                    float x = ((c + 0.5f) / columns - 0.5f) * (width - 0.12f), z = ((r + 0.5f) / rows - 0.5f) * (depth - 0.12f);
                    for (int l = 0; l < leaves; l++, n++)
                    {
                        float size = g.Size < 0.3f ? 0.085f : Roll(seed, n, 5, 0.19f, 0.3f) * (pot || g.Size < 0.8f ? 0.72f : 1f) * (g.Far ? 1.3f : 1f), high = (g.Size < 0.3f ? 0.05f : Roll(seed, n, 3, 0.1f, 0.3f) * (g.Size < 0.8f ? 0.6f : 1f)) * (1f - 0.35f * g.Ripe);
                        var top = new Vector3(x + (Roll(seed, n, 1) - 0.5f) * gap * (leaves > 1 ? 0.3f : 0.9f), high, z + (Roll(seed, n, 2) - 0.5f) * gap * (leaves > 1 ? 0.3f : 0.9f));
                        float b = leaves > 1 ? l * 2.1f + Roll(seed, n, 4) : Roll(seed, n, 4) * 6.283f;
                        bool under = false;
                        foreach ((Vector3 at, float big) in fruit) under |= new Vector2(top.X - at.X, top.Z - at.Z).Length() < big + size * (pot ? 0.12f : 0.34f) && high < big * 1.9f;
                        if (under) continue;
                        Vector3 foot = new Vector3(top.X, 0f, top.Z) - Flat(b) * (0.35f * high + 0.03f);
                        if (!g.Far) Blade(m, foot, top - foot, 0f, 0.0036f, 0.003f, 1, stem, stem, 0.01f, n, Flat(b + 1.4f));
                        float old = g.Ripe * Roll(seed, n, 8);
                        Vector3 own = Vector3.Lerp(tone * Roll(seed, n, 7, 0.78f, 1.2f), new Vector3(0.26f, 0.19f, 0.07f), old > 0.72f ? 0.75f : 0f);
                        Leaf(m, top, Unit(Flat(b) + Up * Roll(seed, n, 6, -0.12f, 0.34f), Up), size, own, 0.3f + 0.7f * Clamp01(high / 0.24f), new Vector2(0.014f, n), g.Far);
                    }
                }
            if (g.Size < 0.8f) return;
            // Runners between them.
            if (!g.Far)
                for (int i = 0; i < Math.Max(3, (int)(width * 5f)); i++)
                {
                    float b = Roll(seed, i, 41) * 6.283f;
                    var foot = new Vector3((Roll(seed, i, 42) - 0.5f) * width * 0.7f, 0.02f, (Roll(seed, i, 43) - 0.5f) * depth * 0.7f);
                    BroadBlade(m, foot, Flat(b) * MathF.Min(0.42f, depth * 0.3f) + Up * 0.09f, 0.1f, 0.007f, 5, stem, stem * 1.2f, 0f, 0f, false, 0f);
                }
            for (int i = 0; i < fruit.Count; i++)
            {
                (Vector3 at, float big) = fruit[i];
                float a = Roll(seed, i, 34) * 6.283f, own = Roll(seed, i, 35, 0.86f, 1.12f);
                var colour = Vector4.Lerp(new Vector4(0.075f, 0.12f, 0.035f, 1f), new Vector4(0.62f, 0.185f, 0.022f, 1f), Smooth(0.2f, 0.95f, g.Ripe * own)) * own;
                Vector3 axis = Unit(Up + Flat(a) * Roll(seed, i, 36, 0.05f, 0.4f), Up);
                Pumpkin(m, at + Up * (big * 0.72f), axis, big, big * 1.5f, colour, g.Far);
                Stalk(m, new[] { at + Up * (big * 0.72f) + axis * (big * 0.55f), at + Up * (big * 0.72f) + axis * (big * 0.92f), at + Up * (big * 0.72f) + axis * (big * 1.12f) + Flat(a + 2f) * (big * 0.22f) }, new[] { big * 0.17f, big * 0.1f, big * 0.12f }, g.Far ? 3 : 6, stem * 0.9f, stem * 1.3f, k => Vector2.Zero);
            }
        }

        /// <summary>A pumpkin: a flattened ball with ten soft ribs, drawn in where its stalk sits.</summary>
        private static void Pumpkin(TreeMesh m, Vector3 centre, Vector3 axis, float radius, float length, Vector4 colour, bool far)
        {
            int sides = far ? 10 : 40, rings = far ? 5 : 12;
            Vector3 right = Unit(Vector3.Cross(axis, new Vector3(0.31f, 0.17f, 0.93f)), Vector3.UnitX), front = Vector3.Cross(right, axis);
            var points = new Vector3[(rings + 1) * (sides + 1)];
            int first = m.Points.Count;
            Vector3 At(float a, float b)
            {
                float ring = MathF.Sin(a), up = -MathF.Cos(a), rib = 1f - (far ? 0f : 0.1f) * MathF.Pow(MathF.Abs(MathF.Sin(b * 5f)) < 1e-4f ? 1f : 1f - MathF.Abs(MathF.Sin(b * 5f)), 2f) * MathF.Sqrt(ring);
                float dip = MathF.Exp(-ring * ring * 9f) * 0.2f;
                return (right * MathF.Cos(b) + front * MathF.Sin(b)) * (radius * MathF.Pow(ring, 0.82f) * rib) + axis * (length * 0.5f * (up > 0f ? up - dip : up + dip * 0.6f));
            }
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float a = Math.Clamp(r / (float)rings, 0.004f, 0.996f) * MathF.PI, b = s % sides / (float)sides * 6.2831853f;
                    Vector3 p = At(a, b), n = Unit(Vector3.Cross(At(a, b + 0.03f) - p, At(MathF.Min(3.13f, a + 0.03f), b) - p), Up);
                    if (Vector3.Dot(n, p) < 0f) n = -n;
                    float groove = MathF.Pow(1f - MathF.Abs(MathF.Sin(b * 5f)), 3f), up = 0.5f + 0.5f * p.Y / radius;
                    Vector4 c = colour * (Mix(0.6f, 1.08f, Clamp01(up)) * (1f - 0.3f * groove));
                    c.W = Mix(0.3f, 1f, Clamp01(up * 1.2f));
                    m.Add(centre + p, n, c, Solid, Vector2.Zero);
                }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = first + r * (sides + 1) + s, b = a + sides + 1;
                    Vector3 outward = m.Normals[a] + m.Normals[b + 1];
                    m.Face(a, a + 1, b + 1, outward);
                    m.Face(a, b + 1, b, outward);
                }
        }

        /// <summary>One broad leaf with five lobes, folded along its middle: the leaf of a pumpkin or a marrow.</summary>
        private static void Leaf(TreeMesh m, Vector3 stalk, Vector3 way, float size, Vector3 tone, float open, Vector2 sway, bool far = false)
        {
            Vector3 side = Unit(Vector3.Cross(Up, way), Vector3.UnitX), over = Unit(Vector3.Cross(way, side), Up);
            if (over.Y < 0f) over = -over;
            int first = m.Points.Count;
            Vector4 Colour(float k) => new Vector4(tone.X * k, tone.Y * k, tone.Z * k * 0.95f, Clamp01(open));
            m.Add(stalk, over, Colour(1.35f * Mix(0.7f, 1.05f, open)), Solid, sway);
            int rim = far ? 7 : 20;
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

        /// <summary>A flower: petals round a middle; <paramref name="open"/> 0 is a bud that shows its colour, 1 is wide open.</summary>
        private static void Bloom(TreeMesh m, Vector3 at, Vector3 up, float size, int petals, Vector4 colour, Vector4 eye, Vector2 sway, float open)
        {
            Vector3 right = Unit(Vector3.Cross(up, new Vector3(0.31f, 0.17f, 0.93f)), Vector3.UnitX), front = Vector3.Cross(right, up);
            float lift = Mix(2.4f, 0.22f, open);
            for (int i = 0; i < petals; i++)
            {
                float a = i * 6.2831853f / petals, h = 0.72f * MathF.PI / petals, own = 0.9f + 0.2f * (i * 7 % petals) / petals;
                Vector3 Dir(float b) => right * MathF.Cos(b) + front * MathF.Sin(b);
                Vector3 Reach(float b, float r, float rise) => at + Unit(Dir(b) + up * (lift + rise), up) * (size * r * own);
                Vector3 n = Unit(up + Dir(a) * (0.25f - 0.5f * lift), Up);
                int first = m.Points.Count;
                m.Add(at + Dir(a) * (size * 0.08f), n, colour * 0.55f, Solid, sway);
                m.Add(Reach(a - h, 0.6f, 0.1f), n, colour * 0.86f, Solid, sway);
                m.Add(Reach(a + h, 0.6f, 0.1f), n, colour * 0.86f, Solid, sway);
                m.Add(Reach(a - h * 0.7f, 0.95f, -0.06f), n, colour, Solid, sway);
                m.Add(Reach(a + h * 0.7f, 0.95f, -0.06f), n, colour, Solid, sway);
                m.Add(Reach(a, 1.04f, -0.12f), n, colour * 1.05f, Solid, sway);
                m.Face(first, first + 1, first + 2, n);
                m.Face(first + 1, first + 3, first + 2, n);
                m.Face(first + 2, first + 3, first + 4, n);
                m.Face(first + 3, first + 5, first + 4, n);
            }
            if (open > 0.4f) Fruit(m, at + up * (size * 0.12f), up, size * 0.3f, size * 0.34f, 6, 2, 0f, eye, sway);
        }

        // Marigolds, poppies, lavender, chamomile: a low clump of leaves under a dozen blooms.
        private static void FlowerPlant(TreeMesh m, Vector3 at, int seed, int n, Growing g)
        {
            var tone = new Vector3(0.082f, 0.134f, 0.048f);
            int sprigs = g.Size < 0.3f ? 4 : g.Size < 0.8f ? 9 : 15;
            if (g.Far) sprigs = Math.Max(3, sprigs / 3);
            float leafy = (g.Size < 0.3f ? 0.34f : g.Size < 0.8f ? 0.75f : 1.05f) * (g.Far ? 1.5f : 1f);
            for (int i = 0; i < sprigs; i++)
            {
                float a = i * 2.39996f + Roll(seed, i, 4), k = i / (sprigs - 1f);
                Sprig(m, i % 3 == 1 ? LeafAtlas.Herb : LeafAtlas.Shoot, at + Up * 0.01f + Flat(a) * (0.03f * g.Size), Unit(Flat(a) + Up * Mix(0.35f, 2.2f, k), Up), Mix(0.2f, 0.27f, k) * Roll(seed, i, 5, 0.85f, 1.15f) * leafy, 0.42f, at, 0.2f * g.Size, 0.28f * g.Size, tone, Roll(seed, i, 6, 0.82f, 1.18f), 0.012f, i, (i & 1) == 0);
            }
            if (g.Size < 1f) return;
            Vector4 colour = (n % 4) switch
            {
                0 => new Vector4(0.76f, 0.25f, 0.015f, 1f),
                1 => new Vector4(0.58f, 0.045f, 0.03f, 1f),
                2 => new Vector4(0.78f, 0.76f, 0.7f, 1f),
                _ => new Vector4(0.27f, 0.17f, 0.55f, 1f)
            };
            var eye = n % 4 == 1 ? new Vector4(0.03f, 0.025f, 0.03f, 1f) : new Vector4(0.62f, 0.36f, 0.03f, 1f);
            var green = new Vector4(0.1f, 0.155f, 0.052f, 0.7f);
            int blooms = g.Far ? 5 : 11;
            for (int i = 0; i < blooms; i++)
            {
                float a = i * 2.39996f + 0.7f, r = 0.19f * MathF.Sqrt((i + 0.5f) / blooms), tall = Roll(seed, i, 7, 0.27f, 0.42f) * (1.1f - r);
                Vector3 way = Up * tall + Flat(a) * r;
                Vector3 top = Blade(m, at + Up * 0.03f, way, 0f, 0.0026f, 0.0024f, 2, green, green, 0.03f, i, Flat(a + 1f));
                Vector3 to = Unit(Up + Flat(a) * Roll(seed, i, 8, 0.15f, 0.8f), Up);
                // Green buds first, then the first flowers among them, then all of them.
                float open = Clamp01(g.Ripe * 2f - Roll(seed, i, 12) * (g.Ripe < 1f ? 1.4f : 0.5f));
                float size = Roll(seed, i, 9, 0.03f, 0.042f) * (g.Far ? 1.35f : 1f);
                Fruit(m, top - to * (size * 0.1f), to, size * 0.3f, size * 0.62f, g.Far ? 3 : 5, 2, 0f, green * 1.2f, new Vector2(0.03f, i));
                if (g.Ripe > 0f) Bloom(m, top + to * (size * 0.12f), to, size * Mix(0.55f, 1f, open), g.Far ? 5 : n % 4 == 1 ? 5 : n % 4 == 2 ? 11 : 8, colour * Roll(seed, i, 10, 0.8f, 1.15f), eye, new Vector2(0.03f, i), open);
            }
        }
    }
}
