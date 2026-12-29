using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>What grows and lies under and between the trees.</summary>
    public enum ShrubKind { YoungSpruce, YoungBirch, Hazel, Bramble, Berries, BerriesPicked, Log, LogSplit, Stump, Boulder, BoulderBroken, Rock, RockMined, Ore, OreMined }

    // Saplings, bushes and old wood on the ground, in two levels of detail.
    public static partial class TreeForge
    {
        public const int ShrubLevels = 2, ShrubVariants = 3, ShrubKinds = 15;

        public static TreeModel Grow(ShrubKind kind, int variant, int level)
        {
            var t = new TreeModel();
            int seed = 8300 + (int)(kind == ShrubKind.BerriesPicked ? ShrubKind.Berries : kind) * 211 + variant * 37;
            switch (kind)
            {
                case ShrubKind.YoungSpruce:
                    SpruceLike(t, new SpruceForm
                    {
                        Height = variant == 0 ? 2.1f : variant == 1 ? 2.4f : 1.35f, Low = 0.12f, Reach = variant == 0 ? 0.8f : variant == 1 ? 0.88f : 0.6f, Fill = 1f, Droop = 0.1f, Lean = 0.02f, Tone = new Vector3(0.072f, 0.118f, 0.05f)
                    }, seed, level + 0, 0.6f);
                    break;
                case ShrubKind.YoungBirch: YoungBirch(t, seed, variant, level); break;
                case ShrubKind.Hazel: Hazel(t, seed, variant, level); break;
                case ShrubKind.Bramble: Canes(t, seed, 0.85f + 0.14f * variant, 1.25f, new Vector3(0.062f, 0.098f, 0.036f), level, 0); break;
                case ShrubKind.Berries: Canes(t, seed, 1.02f, 0.82f, new Vector3(0.07f, 0.116f, 0.04f), level, 34); break;
                case ShrubKind.BerriesPicked: Canes(t, seed, 1.02f, 0.82f, new Vector3(0.07f, 0.116f, 0.04f), level, 0); break;
                case ShrubKind.Log: Log(t, seed, variant, level, false); break;
                case ShrubKind.LogSplit: Log(t, seed, variant, level, true); break;
                case ShrubKind.Stump: OldStump(t, seed, variant, level); break;
                case ShrubKind.Rock:
                case ShrubKind.RockMined: Rock(t, 9400 + variant * 53, variant, level, kind == ShrubKind.RockMined); break;
                case ShrubKind.Ore:
                case ShrubKind.OreMined: Ore(t, 9700 + variant * 53, variant, level, kind == ShrubKind.OreMined); break;
                default: Boulder(t, 9100 + variant * 53, variant, level, kind == ShrubKind.BoulderBroken); break;
            }
            t.Measure();
            return t;
        }

        private static Vector4 Dry(Vector3 p, Vector3 n) => new Vector4(0.8f, 0.74f, 0.66f, 0.7f);

        // The coarse saplings and bushes keep every second or third twig of the fine ones, larger, so that the shape stays when
        // the level changes. Their twigs are folded like the fine ones: a flat one is a line to whoever looks along it, and with
        // few of them that is a hole in the bush. Stems stay so thick up to the top (radius in metres): thinner ones fall
        // apart into dots on the screen at the distances where the coarse mesh is drawn. They end where the last twig begins,
        // which hides their blunt end: any lower, and it would hang in the air.
        private const float CoarseStem = 0.014f, CoarseRod = 0.01f, CoarseEnd = 0.95f, BirchTop = 0.985f;

        // Where a twig of the coarse mesh begins: on the stem as it is drawn there, whose few pieces cut the bends of the fine one.
        private static Vector3 OnStem(Vector3[] path, Vector3 p)
        {
            Vector3 best = path[0];
            for (int i = 0; i + 1 < path.Length; i++)
            {
                Vector3 way = path[i + 1] - path[i], at = path[i] + way * Clamp01(Vector3.Dot(p - path[i], way) / way.LengthSquared());
                if (Vector3.DistanceSquared(at, p) < Vector3.DistanceSquared(best, p)) best = at;
            }
            return best;
        }

        private static void YoungBirch(TreeModel t, int seed, int v, int level)
        {
            float height = v == 0 ? 1.9f : v == 1 ? 2.25f : 1.5f;
            var tone = new Vector3(0.108f, 0.156f, 0.046f);
            int stems = v == 2 ? 3 : v == 0 ? 2 : 1, twig = 0;
            for (int s = 0; s < stems; s++)
            {
                float a = s * 2.4f + Roll(seed, s, 1) * 2f, tall = height * (1f - 0.18f * s), lean = 0.1f + 0.12f * Roll(seed, s, 2), phase = Roll(seed, s, 3) * 6.283f;
                Vector3 foot = Flat(a) * (0.08f * s);
                Vector3 At(float k) => foot + Flat(a) * (tall * lean * k * k) + Up * (tall * k);
                int rows = level == 0 ? 6 : 3;
                var path = new Vector3[rows];
                var width = new float[rows];
                for (int r = 0; r < rows; r++)
                {
                    path[r] = At(r / (rows - 1f) * (level == 0 ? 1f : BirchTop)) - (r == 0 ? Up * 0.15f : Vector3.Zero);
                    width[r] = Mix(0.012f + 0.006f * tall, level == 0 ? 0.003f : CoarseStem, r / (rows - 1f));
                }
                Stem(t.Bark, path, width, level == 0 ? 5 : 3, BirchBark, (r, p, n) => new Vector4(Mix(0.75f, 0.24f, r / (rows - 1f)), Mix(0.66f, 0.17f, r / (rows - 1f)), Mix(0.55f, 0.13f, r / (rows - 1f)), 0.8f), r => new Vector2(0.03f * tall * r / (rows - 1f), phase), 1f, false);
                int many = 6 + (int)(tall * 9f), step = level == 0 ? 1 : 2, first = twig;
                twig += many;
                // The one at the top is always there.
                for (int i = (many - 1) % step; i < many; i += step)
                {
                    int q = first + i;
                    float k = i == many - 1 ? BirchTop : Mix(0.2f, 1f, (i + Roll(seed, q, 4)) / many), b = q * 2.39996f, size = (level == 0 ? 0.5f : 0.64f) * Roll(seed, q, 5, 0.75f, 1.2f) * Mix(1.1f, 0.75f, k);
                    Vector3 way = Unit(Flat(b) + Up * Roll(seed, q, 6, 0.1f, 1.1f), Up);
                    Vector3 side = Unit(Vector3.Cross(way, Up * 0.8f + Flat(b + 1.5f) * 0.7f), Vector3.UnitX) * (size * 0.45f);
                    float shade = Roll(seed, q, 7, 0.84f, 1.16f), open = Mix(0.55f, 1f, k);
                    Card(t.Crown, LeafAtlas.BirchTwig, level == 0 ? At(k) : OnStem(path, At(k)), way * size, side, 0.25f, 0.22f, 1, (p, n) => Unit(Flat(b) * 0.6f + Up * 0.5f + n * 0.7f, Up), (p, w) => LeafShade(tone, open, shade), 0.03f * tall * k, 0.03f * tall * k + 0.03f, phase + i, (i & 1) == 0);
                }
            }
        }

        // Many stems from one stool, arching outwards.
        private static void Hazel(TreeModel t, int seed, int v, int level)
        {
            float height = v == 0 ? 2.7f : v == 1 ? 3.5f : 1.9f;
            var tone = new Vector3(0.088f, 0.138f, 0.04f);
            const int stems = 11, many = 19;
            int step = level == 0 ? 1 : 3;
            for (int s = 0; s < stems; s++)
            {
                float a = s * 2.39996f + Roll(seed, s, 1) * 0.7f, tall = height * Roll(seed, s, 2, 0.66f, 1.05f), bow = Roll(seed, s, 3, 0.18f, 0.62f), phase = Roll(seed, s, 4) * 6.283f;
                Vector3 At(float k) => Flat(a) * (0.07f + tall * bow * (0.35f * k + 0.65f * k * k)) + Up * (tall * (k - 0.22f * bow * k * k * k));
                int rows = level == 0 ? 5 : 3;
                var path = new Vector3[rows];
                var width = new float[rows];
                for (int r = 0; r < rows; r++)
                {
                    path[r] = At(r / (rows - 1f) * (level == 0 ? 1f : CoarseEnd)) - (r == 0 ? Up * 0.12f : Vector3.Zero);
                    width[r] = Mix(0.022f, 0.005f, r / (rows - 1f)) * height / 2.7f;
                    if (level > 0) width[r] = MathF.Max(width[r], CoarseRod);
                }
                Stem(t.Bark, path, width, level == 0 ? 4 : 3, BirchBark, (r, p, n) => new Vector4(0.36f, 0.27f, 0.2f, Mix(0.35f, 0.7f, r / (rows - 1f))), r => new Vector2(0.04f * r / (rows - 1f), phase), 1f, false);
                for (int i = (many - 1) % step; i < many; i += step)
                {
                    int leaf = s * many + i;
                    float k = i == many - 1 ? 0.97f : Mix(0.1f, 0.97f, (i + 0.2f + 0.6f * Roll(seed, leaf, 5)) / many), b = a + (Roll(seed, leaf, 6) - 0.5f) * 4f, size = (level == 0 ? 0.4f : 0.61f) * Roll(seed, leaf, 7, 0.8f, 1.2f) * height / 2.7f;
                    Vector3 way = Unit(Flat(b) * 0.9f + Up * Roll(seed, leaf, 8, -0.1f, 0.85f), Up), c = level == 0 ? At(k) : OnStem(path, At(k));
                    Vector3 side = Unit(Vector3.Cross(way, Up + Flat(b + 2f) * 0.6f), Vector3.UnitX) * (size * 0.46f);
                    float shade = Roll(seed, leaf, 9, 0.84f, 1.16f), reach = height * 0.55f;
                    Card(t.Crown, LeafAtlas.Shoot, c - way * (size * 0.12f), way * size, side, 0.3f, 0.2f, 1, (p, n) => Unit(new Vector3(p.X, 0.6f * p.Y - 0.3f, p.Z) * (0.8f / reach) + Up * 0.45f + n * 0.5f, Up),
                        (p, w) => LeafShade(tone, Clamp01(0.2f + 0.45f * MathF.Sqrt(p.X * p.X + p.Z * p.Z) / reach + 0.42f * p.Y / height), shade), 0.04f * k, 0.04f * k + 0.03f, phase + i, (i & 1) == 0);
                }
            }
        }

        // A low mound of arching canes; berries hang in it if there are any.
        private static void Canes(TreeModel t, int seed, float tall, float wide, Vector3 tone, int level, int berries)
        {
            const int canes = 15, many = 10, skirt = 24;
            int step = level == 0 ? 1 : 3;
            var sprays = new List<(Vector3 Foot, Vector3 Grow, Vector3 Side)>();
            Vector4 Shade(Vector3 p, float shade) => LeafShade(tone, Clamp01(0.1f + 0.4f * (p.X * p.X + p.Z * p.Z) / (wide * wide) + 0.55f * p.Y / tall), shade);
            void Leaves(int q, Vector3 c, float a, float size, float phase, float swing)
            {
                float b = a + (Roll(seed, q, 6) - 0.5f) * 2.6f, shade = Roll(seed, q, 9, 0.82f, 1.18f);
                size *= Roll(seed, q, 7, 0.8f, 1.25f);
                Vector3 way = Unit(Flat(b) + Up * Roll(seed, q, 8, -0.35f, 0.9f), Up), side = Unit(Vector3.Cross(way, Up + Flat(b + 2f) * 0.8f), Vector3.UnitX) * (size * 0.47f);
                c.Y = MathF.Max(c.Y, size * 0.2f);
                sprays.Add((c - way * (size * 0.3f), way * size, side));
                Card(t.Crown, LeafAtlas.Shoot, c - way * (size * 0.3f), way * size, side, 0.3f, 0.25f, 1, (p, n) => Unit(new Vector3(p.X, p.Y * 0.5f, p.Z) * (0.7f / wide) + Up * 0.5f + n * 0.5f, Up), (p, w) => Shade(p, shade), swing, swing + 0.02f, phase, (q & 1) == 0);
            }
            float leafy = (level == 0 ? 0.36f : 0.55f) * (0.45f + 0.55f * tall);
            for (int s = 0; s < canes; s++)
            {
                // Canes root here and there and arch over each other down to the ground.
                float a = s * 2.39996f + Roll(seed, s, 1), stand = wide * 0.45f * MathF.Sqrt(Roll(seed, s, 10)), reach = wide * Roll(seed, s, 2, 0.5f, 1f), high = tall * Roll(seed, s, 3, 0.6f, 1.05f) * (1f - 0.35f * stand / wide), phase = Roll(seed, s, 4) * 6.283f;
                Vector3 foot = Flat(a + 1.9f) * stand;
                Vector3 At(float k) => foot + Flat(a) * (reach * k) + Up * (high * MathF.Sin(MathF.Min(1f, k * 1.02f) * 2.75f) + 0.02f);
                if (level == 0) Stem(t.Bark, new[] { At(0f) - Up * 0.1f, At(0.18f), At(0.36f), At(0.54f), At(0.72f) }, new[] { 0.01f, 0.009f, 0.007f, 0.005f, 0.003f }, 3, SpruceBark, (r, p, n) => new Vector4(0.5f, 0.36f, 0.27f, 0.4f), r => new Vector2(0.007f * r, phase), 1f, false);
                for (int i = step / 2; i < many; i += step) Leaves(s * many + i, At(Mix(0.12f, 1f, (i + 0.5f * Roll(seed, s * many + i, 5) + 0.25f) / many)), a, leafy, phase + i, 0.012f);
            }
            // A skirt of leaves down to the ground hides the feet of the canes.
            for (int i = 0; i < skirt; i += level == 0 ? 1 : 2)
            {
                float a = i * 6.2831853f / skirt + 0.4f * Roll(seed, i, 12);
                Leaves(canes * many + i, Flat(a) * (wide * Roll(seed, i, 13, 0.45f, 0.85f)) + Up * (tall * Roll(seed, i, 14, 0.15f, 0.42f)), a, leafy * 1.1f, i, 0.008f);
            }
            if (berries == 0) return;
            // They sit in twos and threes on the outer sprays, never beside them in the air.
            float Outer((Vector3 Foot, Vector3 Grow, Vector3 Side) g)
            {
                Vector3 p = g.Foot + g.Grow * 0.6f;
                return p.Y / tall + 0.15f * (p.X * p.X + p.Z * p.Z) / (wide * wide);
            }
            sprays.Sort((x, y) => Outer(y).CompareTo(Outer(x)));
            int bearing = Math.Max(1, Math.Min(sprays.Count * 2 / 3, berries / 2));
            for (int i = 0; i < berries; i++)
            {
                (Vector3 Foot, Vector3 Grow, Vector3 Side) g = sprays[i % bearing];
                float k = Roll(seed, i, 21, 0.35f, 0.78f), across = Roll(seed, i, 24, -0.2f, 0.2f), r = 0.02f + 0.007f * Roll(seed, i, 22);
                Vector3 over = Unit(Vector3.Cross(g.Side, g.Grow), Up);
                if (over.Y < 0f) over = -over;
                Vector3 at = g.Foot + g.Grow * k + g.Side * across - Up * (0.25f * g.Grow.Length() * k) + over * (r * 0.3f);
                Berry(t.Crown, at, r, new Vector4(0.36f * Roll(seed, i, 23, 0.7f, 1.2f), 0.022f, 0.035f, 1f), new Vector2(0.03f, i));
            }
        }

        private static void Berry(TreeMesh m, Vector3 c, float r, Vector4 colour, Vector2 sway)
        {
            Vector3[] corners = { Up, -Up, Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ };
            int first = m.Points.Count;
            foreach (Vector3 d in corners) m.Add(c + d * r, d, colour, Solid, sway);
            for (int y = 0; y < 2; y++)
                for (int x = 2; x < 4; x++)
                    for (int z = 4; z < 6; z++) m.Face(first + y, first + x, first + z, corners[y] + corners[x] + corners[z]);
        }

        // A trunk the wind threw long ago: moss on its back, one end broken, stubs of limbs. Split, only a short end is left.
        private static void Log(TreeModel t, int seed, int v, int level, bool split)
        {
            float length = split ? 1.1f : v == 0 ? 5.2f : v == 1 ? 6.8f : 3.9f, girth = v == 0 ? 0.25f : v == 1 ? 0.21f : 0.3f;
            int bark = v == 0 ? SpruceBark : v == 1 ? PineBark : OakBark, rows = level == 0 ? 8 : 4;
            var path = new Vector3[rows];
            var width = new float[rows];
            for (int r = 0; r < rows; r++)
            {
                float k = r / (rows - 1f);
                width[r] = girth * Mix(1.08f, 0.66f, k) * (r == 0 ? 0.94f : 1f);
                // It has sunk a little into the ground.
                path[r] = new Vector3((k - 0.5f) * length, width[r] * 0.72f, 0.07f * MathF.Sin(k * 4f + v));
            }
            Vector4 Skin(Vector3 p, Vector3 n)
            {
                float patch = TextureSynth.Fbm(p.X * 0.13f + v * 0.3f, p.Z * 0.4f + p.Y * 0.2f, 8, 3, seed), moss = Smooth(0.05f, 0.75f, n.Y + patch * 1.3f);
                return new Vector4(Mix(0.85f, 0.4f, moss), Mix(0.8f, 0.45f, moss), Mix(0.72f, 0.23f, moss), Mix(0.42f, 1f, Smooth(-0.8f, 0.5f, n.Y)));
            }
            Stem(t.Bark, path, width, level == 0 ? 12 : 6, bark, (r, p, n) => Skin(p, n), r => Vector2.Zero, 0f, false);
            for (int end = 0; end < 2; end++)
            {
                // The wood shows at both ends, one sawn or rotted flat, the other torn.
                Vector3 c = path[end == 0 ? 0 : rows - 1], way = end == 0 ? -Vector3.UnitX : Vector3.UnitX;
                float w = width[end == 0 ? 0 : rows - 1];
                int sides = level == 0 ? 12 : 6, first = t.Bark.Points.Count, rings = level == 0 ? 5 : 2;
                // Rings of the year, rotting from the heart; the torn end stands in splinters.
                for (int ring = 0; ring <= rings; ring++)
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = k * 6.2831853f / sides, s = 1f - ring / (float)rings, torn = end == 0 ? -0.05f * (1f - s) : Roll(seed, k % sides + ring * 17, 31) * (0.1f + 0.3f * s * (1f - s) * 4f) * w / 0.2f;
                        var d = new Vector3(0f, MathF.Sin(a), MathF.Cos(a));
                        float tone = (ring == 0 ? 0.42f : (ring & 1) == 1 ? 0.92f : 0.74f) * Mix(0.55f, 1f, s) * Roll(seed, k % sides + ring * 13, 33, 0.85f, 1.1f);
                        t.Bark.Add(c + d * (w * 0.99f * s) + way * torn, way, new Vector4(tone, tone * 0.82f, tone * 0.6f, 0.9f), new Vector3(k / (float)sides * 2f, s * 0.2f, DeadBark), Vector2.Zero);
                    }
                for (int ring = 0; ring < rings; ring++)
                    for (int k = 0; k < sides; k++)
                    {
                        int at = first + ring * (sides + 1) + k;
                        t.Bark.Face(at, at + 1, at + sides + 1, way);
                        t.Bark.Face(at + 1, at + sides + 2, at + sides + 1, way);
                    }
            }
            // What is left of its limbs: most broken off short and blunt, one or two longer and bent, all over its back.
            int stubs = split ? 1 : level == 0 ? 7 : 3;
            for (int i = 0; i < stubs; i++)
            {
                float k = Mix(0.22f, 0.94f, (i + Roll(seed, i, 40)) / stubs), a = i * 2.4f + Roll(seed, i, 41, -0.5f, 0.5f), l = i % 3 == 1 ? Roll(seed, i, 42, 0.3f, 0.7f) : Roll(seed, i, 42, 0.05f, 0.16f), thick = Roll(seed, i, 43, 0.022f, 0.045f);
                a = 1.5708f + 1.35f * MathF.Sin(a);
                Vector3 from = new Vector3((k - 0.5f) * length, girth * 0.66f, 0f), d = Unit(new Vector3(Roll(seed, i, 44, -0.1f, 0.6f), MathF.Sin(a), MathF.Cos(a)), Up), bend = new Vector3(Roll(seed, i, 45, -0.3f, 0.3f), Roll(seed, i, 46, -0.1f, 0.35f), Roll(seed, i, 47, -0.3f, 0.3f)) * l;
                Stem(t.Bark, new[] { from + d * girth * 0.5f, from + d * (girth * 0.95f + l * 0.5f), from + d * (girth * 0.95f + l) + bend }, new[] { thick * 1.5f, thick, thick * (l > 0.2f ? 0.4f : 0.8f) }, 5, bark == OakBark ? OakBark : DeadBark, (r, p, n) => Dry(p, n) * 0.85f, r => Vector2.Zero, 1f);
            }
        }

        // The rotten foot of a tree that broke off, sunk in moss.
        private static void OldStump(TreeModel t, int seed, int v, int level)
        {
            float girth = v == 0 ? 0.26f : v == 1 ? 0.33f : 0.2f, high = v == 0 ? 0.42f : v == 1 ? 0.3f : 0.62f;
            int sides = level == 0 ? 14 : 7;
            Vector4 Skin(Vector3 p, Vector3 n)
            {
                float moss = Smooth(-0.1f, 0.6f, p.Y / high + 0.5f * MathF.Sin(MathF.Atan2(n.Z, n.X) * 2f + v));
                return new Vector4(Mix(1.15f, 0.62f, moss), Mix(1.05f, 0.72f, moss), Mix(0.94f, 0.34f, moss), Mix(0.62f, 1f, Smooth(-0.05f, 0.3f, p.Y)));
            }
            Stem(t.Bark, new[] { -Up * 0.25f, Vector3.Zero, Up * high * 0.3f, Up * high }, new[] { girth * 1.75f, girth * 1.5f, girth * 1.12f, girth }, sides, v == 1 ? OakBark : SpruceBark, (r, p, n) => Skin(p, n), r => Vector2.Zero, 0f, false, 0.3f);
            // An old cut: grey wood in rings, split from the heart outwards, crumbling at the rim and green where the rain stands.
            const int circles = 6;
            int first = t.Bark.Points.Count;
            float split = Roll(seed, 0, 53) * 6.283f;
            for (int ring = 0; ring <= circles; ring++)
                for (int k = 0; k <= sides; k++)
                {
                    float s = 1f - ring / (float)circles, a = k * 6.2831853f / sides, chip = Roll(seed, k % sides, 51) * Roll(seed, k % sides, 52);
                    float gap = MathF.Exp(-MathF.Pow(MathF.IEEERemainder(a - split, 6.2831853f) * (0.6f + 2.4f * s), 2f)), y = high + (ring == 0 ? -0.01f : 0.05f * chip * s - 0.05f * (1f - s) * (1f - s) - 0.035f * gap * s);
                    float moss = Smooth(0.45f, 0.85f, Roll(seed, k % sides + ring * 19, 54) * 0.5f + 0.55f * (1f - MathF.Abs(s - 0.6f))), tone = ((ring & 1) == 0 ? 1.12f : 0.9f) * Mix(0.62f, 1f, s) * (1f - 0.45f * gap) * Roll(seed, k % sides + ring * 23, 55, 0.9f, 1.1f);
                    var n = Unit(Up + new Vector3(Roll(seed, k % sides + ring * 29, 56) - 0.5f, 0f, Roll(seed, k % sides + ring * 31, 57) - 0.5f) * 0.4f + (ring == 0 ? Flat(a) * 0.8f : Vector3.Zero), Up);
                    t.Bark.Add(Flat(a) * (girth * s * (ring == 0 ? 1f : 0.985f)) + Up * y, n, new Vector4(tone * Mix(1f, 0.62f, moss), tone * Mix(0.92f, 0.7f, moss), tone * Mix(0.8f, 0.36f, moss), Mix(0.7f, 1f, s)), new Vector3(k / (float)sides * 2f, s * 0.2f, DeadBark), Vector2.Zero);
                }
            for (int ring = 0; ring < circles; ring++)
                for (int k = 0; k < sides; k++)
                {
                    int a = first + ring * (sides + 1) + k, b = a + 1, c = a + sides + 1, d = c + 1;
                    t.Bark.Face(a, c, b, Up);
                    if (ring < circles - 1) t.Bark.Face(b, c, d, Up);
                }
        }
    }
}
