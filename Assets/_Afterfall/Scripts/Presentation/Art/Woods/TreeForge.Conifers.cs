using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    // Spruces with whorls of drooping boughs, pines with a bare trunk under tufted, spreading limbs.
    public static partial class TreeForge
    {
        private struct SpruceForm
        {
            public float Height, Low, Reach, Fill, Droop, Lean;
            public Vector3 Tone;
        }

        private static SpruceForm SpruceShape(int v)
        {
            switch (v)
            {
                case 0: return new SpruceForm { Height = 15.5f, Low = 3.1f, Reach = 2.55f, Fill = 1f, Droop = 0.5f, Lean = 0.05f, Tone = new Vector3(0.056f, 0.088f, 0.042f) };
                case 1: return new SpruceForm { Height = 18f, Low = 5.6f, Reach = 2.2f, Fill = 0.86f, Droop = 0.62f, Lean = -0.12f, Tone = new Vector3(0.062f, 0.088f, 0.036f) }; // from the depth of the forest
                case 2: return new SpruceForm { Height = 12f, Low = 1.1f, Reach = 2.45f, Fill = 1f, Droop = 0.38f, Lean = 0.04f, Tone = new Vector3(0.05f, 0.088f, 0.05f) }; // grown in the open
                default: return new SpruceForm { Height = 8.2f, Low = 0.45f, Reach = 1.7f, Fill = 1f, Droop = 0.26f, Lean = 0.03f, Tone = new Vector3(0.068f, 0.108f, 0.046f) }; // young
            }
        }

        private static void Spruce(TreeModel t, int v, int level) => SpruceLike(t, SpruceShape(v), 3100 + v * 97, level, 1f);

        /// <summary>Also the young ones of the undergrowth: <paramref name="twig"/> scales the sprays.</summary>
        private static void SpruceLike(TreeModel t, SpruceForm f, int seed, int level, float twig)
        {
            Vector3 Axis(float y)
            {
                float k = y / f.Height;
                return new Vector3(MathF.Sin(k * 5.1f + seed) * 0.06f + f.Lean * k * k * 2f, 0f, MathF.Cos(k * 4.3f + seed) * 0.06f) * (f.Height / 14f) + Up * y;
            }
            float girth = f.Height * 0.0132f + 0.02f;
            float Girth(float y) => girth * MathF.Pow(MathF.Max(0f, 1f - y / (f.Height + 0.1f)), 0.82f) + 0.012f * (f.Height / 14f);
            Trunk(t.Bark, Axis, Girth, f.Height - 0.25f, level, level == 0 ? 11 : level == 1 ? 6 : 4, seed, SpruceBark, y => new Vector4(1f, 1f, 1f, Mix(1f, 0.5f, Smooth(f.Low - 0.3f, f.Low + 1.6f, y))), f.Height);

            // Dead twigs that the shade killed, some of them snapped short.
            int dry = level == 0 ? (int)(f.Low * 6.5f) : level == 1 ? (int)(f.Low * 2f) : 0;
            for (int i = 0; i < dry; i++)
            {
                float y = Mix(0.9f, f.Low + 0.9f, (i + Roll(seed, i, 1)) / dry), a = i * 2.39996f + Roll(seed, i, 2);
                bool snapped = Roll(seed, i, 3) < 0.4f;
                float l = snapped ? 0.16f + 0.2f * Roll(seed, i, 4) : 0.5f + 0.75f * Roll(seed, i, 4);
                Vector3 from = Axis(y), d = Unit(Flat(a) + Up * (-0.1f - 0.35f * Roll(seed, i, 5)), Up), mid = from + d * l * 0.55f, end = from + d * l + Up * (-0.12f * l);
                Stem(t.Bark, new[] { from, mid, end }, new[] { 0.022f, 0.013f, 0.005f }, 3, DeadBark, (k, p, n) => new Vector4(0.85f, 0.8f, 0.75f, 0.7f), k => new Vector2(k * 0.012f, a), 1f, false);
                if (!snapped && level == 0)
                    Card(t.Crown, LeafAtlas.BareTwig, from + d * l * 0.3f, d * (l * 0.95f), Unit(Vector3.Cross(d, Up), Vector3.UnitX) * (l * 0.42f), 0f, 0.12f, 1, (p, n) => n, (p, k) => new Vector4(0.16f, 0.135f, 0.11f, 0.7f), 0.005f, 0.04f, a);
            }

            // Whorls of boughs, closer together towards the top; short and rising there, long and hanging below.
            Vector3 heart(float y) => Axis(y);
            float crown = f.Height - f.Low;
            int ring = 0, bough = 0;
            for (float y = f.Low; y < f.Height - 0.3f; ring++)
            {
                float k = (y - f.Low) / crown;
                int many = k > 0.93f ? 4 : 5 + (Roll(seed, ring, 11) > 0.45f ? 1 : 0);
                float spin = Roll(seed, ring, 12) * 6.283f;
                for (int i = 0; i < many; i++, bough++)
                {
                    if (Roll(seed, bough, 13) > f.Fill) continue;
                    float a = spin + i * 6.2831853f / many + (Roll(seed, bough, 14) - 0.5f) * 0.55f, at = y + (Roll(seed, bough, 15) - 0.5f) * 0.3f;
                    float reach = f.Reach * MathF.Pow(1f - k, 0.92f) * Mix(0.72f, 1f, Smooth(0f, 0.16f, k)) * Roll(seed, bough, 16, 0.72f, 1.16f) + 0.1f * twig;
                    SpruceBough(t, Axis(at), Flat(a), reach, k, f, seed + bough * 7, level, twig, heart);
                }
                y += Mix(0.5f, 0.27f, k) * (0.82f + 0.36f * Roll(seed, ring, 17)) * MathF.Min(1f, 0.35f + f.Height / 20f);
            }
            // The leader.
            Vector3 top = Axis(f.Height - 0.75f * twig);
            int blades = level == 2 ? 1 : 2;
            for (int i = 0; i < blades; i++)
                Card(t.Crown, LeafAtlas.SpruceTwig, top, Axis(f.Height + 0.15f * twig) - top, Flat(i * 1.5708f + 0.4f) * (0.2f * twig), 0f, 0f, 1, (p, n) => Unit(n + Up, Up), (p, c) => new Vector4(f.Tone * 1.15f, 1f), 0.01f, 0.03f, 0f);
        }

        private static void SpruceBough(TreeModel t, Vector3 root, Vector3 way, float reach, float k, SpruceForm f, int seed, int level, float twig, Func<float, Vector3> heart)
        {
            // Rising near the top, hanging below, the end always curving up again.
            float rise = Mix(-0.12f, 0.72f, MathF.Pow(k, 0.85f)), hang = f.Droop * (1f - 0.7f * k) * (0.8f + 0.4f * Roll(seed, 1)), phase = Roll(seed, 2) * 6.283f;
            Vector3 At(float s) => root + way * (reach * s * (1f - 0.06f * hang)) + Up * (reach * (rise * s - hang * s * s + 0.3f * hang * MathF.Pow(s, 5f)));
            Vector3 Toward(float s) => Unit(At(s + 0.05f) - At(s - 0.05f), way);
            Vector3 aside = Vector3.Cross(way, Up);
            float tint = Roll(seed, 3, 0, 0.86f, 1.14f), warm = Roll(seed, 4, 0, 0.9f, 1.14f);
            Vector4 Shade(Vector3 p, float s)
            {
                Vector3 c = heart(p.Y);
                float outer = Clamp01(MathF.Sqrt((p.X - c.X) * (p.X - c.X) + (p.Z - c.Z) * (p.Z - c.Z)) / MathF.Max(0.3f, reach));
                float open = Clamp01(0.16f + 0.62f * outer * outer + 0.25f * k + 0.12f * s);
                // Fresh ends are lighter and yellower.
                float light = tint * Mix(0.62f, 1.16f, open);
                return new Vector4(f.Tone.X * light * warm * Mix(0.94f, 1.1f, open), f.Tone.Y * light, f.Tone.Z * light * Mix(1.06f, 0.9f, open), open);
            }
            Vector3 Lit(Vector3 p, Vector3 n)
            {
                Vector3 c = heart(p.Y);
                return Unit(Unit(new Vector3(p.X - c.X, 0f, p.Z - c.Z), way) * 0.75f + Up * 0.5f + n * 0.7f, Up);
            }
            float swing = 0.05f * reach;
            // Short shoots across the foot of the bough: whoever looks in from outside sees them before the trunk.
            if (k < 0.95f)
            {
                float side = (seed & 1) == 0 ? 1f : -1f, l = (0.34f * reach + 0.34f * twig) * Roll(seed, 7, 0, 0.85f, 1.2f), out1 = MathF.Min(0.4f, 0.16f + 0.1f * reach);
                Vector3 grow = Unit(aside * side - Up * (0.25f + 0.5f * hang) + way * 0.2f, aside);
                Card(t.Crown, level == 0 ? LeafAtlas.SpruceTwig : LeafAtlas.SpruceBough, root + way * out1 - grow * (l * 0.45f), grow * l, Unit(Up + aside * (side * 0.3f), Up) * (l * 0.44f), 0f, 0f, 1, Lit, Shade, 0f, 0.02f, phase, side > 0f);
            }

            if (level < 2 && reach > 0.5f)
            {
                float thick = 0.008f + reach * 0.011f;
                Stem(t.Bark, level == 0 ? new[] { At(0f), At(0.33f), At(0.66f), At(0.95f) } : new[] { At(0f), At(0.8f) }, level == 0 ? new[] { thick, thick * 0.75f, thick * 0.45f, 0.004f } : new[] { thick, 0.006f }, 3, SpruceBark,
                    (i, p, n) => new Vector4(0.8f, 0.76f, 0.7f, 0.45f), i => new Vector2(swing * (level == 0 ? i / 3f : i), phase), 1f, false);
            }

            if (level > 0)
            {
                // One painted bough, folded and bent, and below it the twigs that hang from it.
                float wide = reach * (level == 1 ? 0.56f : 0.68f) + 0.16f;
                Vector3 foot = At(0.02f), end = At(1.02f);
                Card(t.Crown, LeafAtlas.SpruceBough, foot, end - foot, aside * wide, 0.62f, -0.1f * hang, level == 1 ? 2 : 1, Lit, Shade, 0f, swing, phase, Roll(seed, 5) > 0.5f);
                // What hangs below it fills the tree seen from the side.
                if (level == 1 || seed % 3 != 0)
                    Card(t.Crown, LeafAtlas.SpruceBough, At(0.24f), At(1f) - At(0.24f) - Up * (reach * 0.34f), Unit(aside * 0.35f + Up, Up) * (reach * 0.34f + 0.12f), 0f, 0f, 1, Lit, Shade, 0.3f * swing, swing, phase, Roll(seed, 6) > 0.5f);
                return;
            }

            // Close by, twig by twig: to both sides, hanging the more the older the bough, and one at the end.
            int pairs = reach > 1.7f ? 5 : reach > 1f ? 4 : reach > 0.55f ? 2 : 1;
            // The twigs of the crown's tip are as short as its boughs.
            float small = MathF.Min(0.4f, 0.12f + 0.4f * reach) * twig;
            for (int i = 0; i < pairs; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int q = i * 2 + (side > 0 ? 1 : 0);
                    float s = Mix(0.08f, 0.84f, (i + 0.25f + 0.5f * Roll(seed, q, 21)) / pairs);
                    float l = (0.36f * reach * (1.25f - s) + small) * Roll(seed, q, 22, 0.82f, 1.18f);
                    float open = Mix(0.95f, 0.6f, s) + (Roll(seed, q, 23) - 0.5f) * 0.3f;
                    Vector3 along = Toward(s), down = -Up * (hang * Mix(1.25f, 0.6f, k) * (0.65f + 0.7f * Roll(seed, q, 24)));
                    Vector3 grow = Unit(along * MathF.Cos(open) + aside * (side * MathF.Sin(open)) + down, along);
                    // The card leans off the bough like a roof.
                    Vector3 flank = Unit(Vector3.Cross(grow, Unit(Up + aside * (side * (0.55f + 0.5f * hang)) + way * (0.35f * (Roll(seed, q, 25) - 0.3f)), Up)), aside);
                    Card(t.Crown, LeafAtlas.SpruceTwig, At(s) - along * 0.04f, grow * l, flank * (l * 0.42f), 0.35f, 0.14f, 1, Lit, Shade, swing * s, swing * s + 0.05f * l, phase + q, Roll(seed, q, 26) > 0.5f);
                }
            // Short twigs straight below the bough fill it out seen from the side.
            int curtain = reach > 1.5f ? 3 : reach > 0.7f ? 2 : 1;
            for (int i = 0; i < curtain; i++)
            {
                float s = Mix(0.14f, 0.86f, (i + Roll(seed, i, 31)) / curtain), l = (0.24f * reach + 0.24f * twig) * Roll(seed, i, 32, 0.8f, 1.2f);
                Vector3 along = Toward(s), grow = Unit(-Up * (0.55f + 0.5f * hang) + along * 0.75f + aside * (Roll(seed, i, 33) - 0.5f) * 0.6f, -Up);
                Card(t.Crown, LeafAtlas.SpruceTwig, At(s) + Up * 0.03f, grow * l, Unit(along - grow * Vector3.Dot(along, grow), along) * (l * 0.45f), 0f, 0f, 1, Lit, (p, c) =>
                {
                    Vector4 dark = Shade(p, c);
                    return new Vector4(dark.X * 0.86f, dark.Y * 0.86f, dark.Z * 0.9f, dark.W * 0.8f);
                }, swing * s, swing * s + 0.06f * l, phase + i, Roll(seed, i, 34) > 0.5f);
            }
            float tip = (0.3f * reach + small) * Roll(seed, 41, 0, 0.9f, 1.1f);
            Vector3 last = Toward(0.88f);
            Card(t.Crown, LeafAtlas.SpruceTwig, At(1f) - last * (tip * 0.62f), last * tip, aside * (tip * 0.44f), 0.45f, 0f, 1, Lit, Shade, swing * 0.7f, swing * 1.15f, phase);
        }

        private struct PineForm
        {
            public float Height, Low, Reach, Top, Bend, Orange;
            public int Limbs;
            public Vector3 Tone;
        }

        private static PineForm PineTree(int v)
        {
            switch (v)
            {
                case 0: return new PineForm { Height = 11.6f, Low = 6.1f, Reach = 2.35f, Top = 0.5f, Bend = 0.16f, Orange = 0.9f, Limbs = 17, Tone = new Vector3(0.068f, 0.098f, 0.05f) };
                case 1: return new PineForm { Height = 12.6f, Low = 7.6f, Reach = 2.0f, Top = 0.42f, Bend = -0.2f, Orange = 1f, Limbs = 15, Tone = new Vector3(0.075f, 0.1f, 0.046f) };
                case 2: return new PineForm { Height = 10.2f, Low = 4.2f, Reach = 2.75f, Top = 0.62f, Bend = 0.42f, Orange = 0.7f, Limbs = 19, Tone = new Vector3(0.066f, 0.1f, 0.056f) }; // wind-bent, from the edge
                default: return new PineForm { Height = 8.8f, Low = 2.2f, Reach = 1.9f, Top = 0.22f, Bend = 0.06f, Orange = 0.45f, Limbs = 23, Tone = new Vector3(0.078f, 0.112f, 0.052f) }; // young, still pointed
            }
        }

        private static void Pine(TreeModel t, int v, int level)
        {
            PineForm f = PineTree(v);
            int seed = 4700 + v * 131;
            Vector3 Axis(float y)
            {
                float k = y / f.Height;
                return new Vector3(f.Bend * MathF.Sin(k * 3.4f + v) + 0.05f * MathF.Sin(k * 11f), 0f, f.Bend * 0.6f * MathF.Sin(k * 4.7f + 1.3f + v)) * Smooth(0f, 0.2f, k) + Up * y;
            }
            float girth = f.Height * 0.0165f + 0.045f;
            float Girth(float y) => girth * Mix(1f, 0.16f, MathF.Pow(Clamp01(y / f.Height), 1.15f));
            // Grey-brown plates below; higher up the young bark is thin and glows orange.
            Trunk(t.Bark, Axis, Girth, f.Height - 0.5f, level, level == 0 ? 12 : level == 1 ? 7 : 4, seed, PineBark, y =>
            {
                float o = f.Orange * Smooth(f.Height * 0.3f, f.Height * 0.62f, y);
                return new Vector4(Mix(1f, 1.75f, o), Mix(1f, 1.12f, o), Mix(1f, 0.72f, o), Mix(1f, 0.6f, Smooth(f.Low, f.Low + 1.5f, y)));
            }, f.Height);

            int stubs = level == 0 ? 9 : level == 1 ? 4 : 0;
            for (int i = 0; i < stubs; i++)
            {
                float y = Mix(2f, f.Low, (i + Roll(seed, i, 1)) / stubs), a = i * 2.4f + Roll(seed, i, 2), l = 0.12f + 0.6f * Roll(seed, i, 3) * Roll(seed, i, 4);
                if (y > f.Low) continue;
                Vector3 d = Unit(Flat(a) + Up * (0.35f - 0.5f * Roll(seed, i, 5)), Up), from = Axis(y) + d * (Girth(y) * 0.6f);
                Stem(t.Bark, new[] { from, from + d * l * 0.6f, from + d * l - Up * 0.06f * l }, new[] { 0.02f, 0.013f, 0.004f }, 4, DeadBark, (k, p, n) => new Vector4(0.7f, 0.63f, 0.56f, 0.9f), k => new Vector2(0f, 0f), 1f);
            }

            var heart = Axis(Mix(f.Low, f.Height, 0.45f));
            float tall = (f.Height - f.Low) * 0.55f;
            float Open(Vector3 p)
            {
                var d = new Vector3((p.X - heart.X) / f.Reach, (p.Y - heart.Y) / tall, (p.Z - heart.Z) / f.Reach);
                return Clamp01(0.22f + 0.45f * MathF.Min(1.2f, d.LengthSquared()) + 0.3f * Clamp01((p.Y - f.Low) / (f.Height - f.Low)));
            }
            Vector3 Outward(Vector3 p) => Unit(new Vector3((p.X - heart.X) / f.Reach, (p.Y - heart.Y) / tall * 0.8f + 0.35f, (p.Z - heart.Z) / f.Reach), Up);
            int tuft = 0;
            for (int i = 0; i <= f.Limbs; i++)
            {
                bool leader = i == f.Limbs;
                float k = leader ? 1f : (i + 0.4f * Roll(seed, i, 11)) / f.Limbs, y = Mix(f.Low, f.Height - 0.7f, MathF.Pow(k, 0.9f)), a = i * 2.39996f + (Roll(seed, i, 12) - 0.5f) * 0.9f;
                // Old pines are widest near the top, young ones at the bottom.
                float outline = MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow((k - f.Top) / (k < f.Top ? f.Top + 0.45f : 1.12f - f.Top), 2f)));
                float reach = leader ? 0.7f : f.Reach * outline * Roll(seed, i, 13, 0.62f, 1.12f), rise = Mix(0.12f, 0.95f, k) + (Roll(seed, i, 14) - 0.5f) * 0.4f, phase = Roll(seed, i, 15) * 6.283f;
                Vector3 way = leader ? Unit(Flat(a) * 0.25f + Up, Up) : Flat(a), root = Axis(y);
                Vector3 bow = Vector3.Cross(way, Up) * ((Roll(seed, i, 16) - 0.5f) * 0.5f);
                Vector3 At(float s) => root + way * (reach * s) + Up * (leader ? 0f : reach * (rise * s * s + 0.06f * MathF.Sin(s * 6f))) + bow * (reach * s * (1f - s) * 1.4f);
                float thick = MathF.Min(Girth(y) * 0.62f, 0.02f + reach * 0.021f), swing = 0.045f * reach;
                {
                    int rows = level == 0 ? 5 : level == 1 ? 3 : 2;
                    var path = new Vector3[rows];
                    var width = new float[rows];
                    for (int r = 0; r < rows; r++)
                    {
                        path[r] = At(r / (rows - 1f) * 0.97f);
                        width[r] = Mix(thick, 0.008f, r / (rows - 1f));
                    }
                    Stem(t.Bark, path, width, level == 0 ? 5 : 3, PineBark, (r, p, n) => new Vector4(Mix(1.7f, 1.2f, r / 4f), Mix(1.1f, 1f, r / 4f), 0.76f, 0.6f), r => new Vector2(swing * r / (rows - 1f), phase), 1f, false);
                }
                // Tufts sit on short twigs along the outer half of the limb.
                int tufts = leader ? 3 : Math.Max(2, (int)(reach * 2.5f + 1.2f));
                for (int j = 0; j < tufts; j++, tuft++)
                {
                    float s = leader ? 0.3f + 0.3f * j : Mix(0.42f, 1f, j / (tufts - 1f)), off = Roll(seed, tuft, 21) * 6.283f;
                    float loose = Mix(0.42f, 0.06f, Smooth(0.6f, 1f, s)) * (0.5f + 0.35f * reach);
                    Vector3 on = At(MathF.Min(1f, s)), c = on + (Vector3.Cross(way, Up) * MathF.Cos(off) + Up * (0.35f + 0.5f * MathF.Abs(MathF.Sin(off)))) * loose;
                    if (level < 2 && loose > 0.1f)
                        Stem(t.Bark, level == 0 ? new[] { At(s - 0.12f), Vector3.Lerp(on, c, 0.5f) - Up * 0.03f, c } : new[] { At(s - 0.12f), c }, level == 0 ? new[] { 0.016f, 0.012f, 0.007f } : new[] { 0.017f, 0.009f }, 3, PineBark, (r, p, n) => new Vector4(1.2f, 1f, 0.8f, 0.5f), r => new Vector2(swing * s, phase), 1f, false);
                    PineTuft(t.Crown, c, Unit(c - on + way * 0.6f + Up * 0.45f, Up), 0.5f + 0.13f * Roll(seed, tuft, 22), f.Tone * Roll(seed, tuft, 23, 0.84f, 1.16f), Open, Outward, swing * s, phase, seed + tuft * 13, level);
                }
            }
        }

        /// <summary>A ball of needles: cards that spring from one point, most of them forwards and up.</summary>
        private static void PineTuft(TreeMesh m, Vector3 c, Vector3 way, float size, Vector3 tone, Func<Vector3, float> open, Func<Vector3, Vector3> outward, float swing, float phase, int seed, int level)
        {
            int cards = level == 0 ? 8 : level == 1 ? 4 : 2;
            size *= level == 0 ? 1.3f : level == 1 ? 1.65f : 2f;
            float spin = Roll(seed, 1) * 6.283f;
            Vector3 right = Unit(Vector3.Cross(way, new Vector3(0.2f, 0.1f, 0.97f)), Vector3.UnitX), ahead = Vector3.Cross(right, way);
            for (int i = 0; i < cards; i++)
            {
                float a = spin + i * 2.39996f, lean = level == 2 ? 0.3f + 0.9f * i : Mix(0.35f, 1.5f, (i + 0.5f) / cards);
                Vector3 off = right * MathF.Cos(a) + ahead * MathF.Sin(a), grow = Unit(way * MathF.Cos(lean) + off * MathF.Sin(lean) + Up * 0.12f, way);
                Vector3 side = Unit(Vector3.Cross(grow, Unit(Up * 0.7f + off * 0.6f + new Vector3(Roll(seed, i, 2) - 0.5f, 0f, Roll(seed, i, 3) - 0.5f) * 1.4f, Up)), right);
                float l = size * Roll(seed, i, 4, 0.85f, 1.15f), back = level == 2 ? 0.45f : 0.3f;
                Card(m, LeafAtlas.PineTuft, c - grow * (l * back), grow * l, side * (l * 0.5f), level == 0 ? 0.3f : 0f, 0f, 1,
                    (p, n) => Unit(outward(p) * 0.85f + Unit(p - c, Up) * 0.45f + n * 0.4f, Up),
                    (p, k) =>
                    {
                        float o = open(p), light = Mix(0.62f, 1.18f, o * Mix(0.8f, 1.1f, k));
                        return new Vector4(tone.X * light * Mix(0.95f, 1.1f, o), tone.Y * light, tone.Z * light * Mix(1.1f, 0.88f, o), o);
                    }, swing, swing + 0.035f, phase + i, (i & 1) == 1);
            }
        }

        /// <summary>
        /// A standing trunk up to <paramref name="top"/>, flared at the root and sunk into the ground, darker and mossy
        /// at its foot. <paramref name="skin"/> gives its colour and openness by height.
        /// </summary>
        private static void Trunk(TreeMesh m, Func<float, Vector3> axis, Func<float, float> girth, float top, int level, int sides, int seed, int bark, Func<float, Vector4> skin, float height)
        {
            var rows = new List<float> { -0.5f, 0f };
            if (level == 0) rows.AddRange(new[] { 0.12f, 0.3f, 0.6f, 1.1f });
            else if (level == 1) rows.AddRange(new[] { 0.25f, 0.9f });
            int more = level == 0 ? 9 : level == 1 ? 5 : 2;
            float from = rows[rows.Count - 1];
            for (int i = 1; i <= more; i++) rows.Add(Mix(from, top, MathF.Pow(i / (float)more, 0.92f)));
            var path = new Vector3[rows.Count];
            var width = new float[rows.Count];
            // An oak stands on buttresses, a birch goes into the ground nearly straight.
            float spread = level == 2 ? 0.12f : bark == OakBark ? 0.75f : bark == SpruceBark ? 0.55f : bark == PineBark ? 0.42f : 0.26f;
            for (int i = 0; i < path.Length; i++)
            {
                path[i] = axis(MathF.Max(0f, rows[i])) + Up * MathF.Min(0f, rows[i]);
                width[i] = girth(MathF.Max(0f, rows[i])) * (1f + spread * MathF.Exp(-MathF.Max(0f, rows[i]) * 4.5f / MathF.Min(1f, height / 9f)));
            }
            float wet = Roll(seed, 91) * 6.283f;
            // On pale bark the same moss and the splashed earth stand out darker.
            Vector3 green = bark == BirchBark || bark == DeadBark ? new Vector3(0.36f, 0.4f, 0.2f) : new Vector3(0.52f, 0.62f, 0.33f);
            Stem(m, path, width, sides, bark, (i, p, n) =>
            {
                Vector4 c = skin(p.Y);
                float moss = Clamp01(Vector3.Dot(n, Flat(wet)) * 0.8f + 0.45f) * Smooth(1.9f, 0f, p.Y) * 0.8f;
                // Moss keeps the light of the bark and takes its colour.
                return new Vector4(c.X * Mix(1f, green.X, moss), c.Y * Mix(1f, green.Y, moss), c.Z * Mix(1f, green.Z, moss), c.W * Mix(0.5f, 1f, Smooth(-0.1f, 0.8f, p.Y)));
            }, i => Vector2.Zero, 0f, false, level == 0 ? 0.22f : 0f);
        }
    }
}
