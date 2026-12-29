using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    // Boulders with moss on their backs, and what is left standing of a felled tree.
    public static partial class TreeForge
    {
        private static void Boulder(TreeModel t, int seed, int v, int level, bool broken) =>
            Stone(t, seed, Vector3.Zero, v == 0 ? new Vector3(0.95f, 0.72f, 0.8f) : v == 1 ? new Vector3(1.25f, 0.55f, 0.95f) : new Vector3(0.7f, 0.86f, 0.74f), level, broken, 22f, broken ? 0f : 1f, 0f);

        // A block of stone in the open, sharper than a boulder and with little on it.
        private static void Rock(TreeModel t, int seed, int v, int level, bool mined) =>
            Stone(t, seed, Vector3.Zero, v == 0 ? new Vector3(0.62f, 0.52f, 0.56f) : v == 1 ? new Vector3(0.7f, 0.42f, 0.6f) : new Vector3(0.52f, 0.58f, 0.5f), level, mined, 42f, mined ? 0f : 0.3f, 0f);

        // Two blocks with iron in them, rusty where the veins come out.
        private static void Ore(TreeModel t, int seed, int v, int level, bool mined)
        {
            Stone(t, seed, new Vector3(-0.12f, 0f, 0.06f), v == 0 ? new Vector3(0.88f, 0.8f, 0.78f) : v == 1 ? new Vector3(0.96f, 0.66f, 0.8f) : new Vector3(0.78f, 0.88f, 0.76f), level, mined, 42f, 0f, 1f);
            Stone(t, seed + 7, new Vector3(0.62f, 0f, -0.36f), new Vector3(0.46f, 0.42f, 0.44f), level, mined, 42f, 0f, 1f);
        }

        // A ball cut by a dozen planes; the higher <c>sharp</c>, the less its corners are worn.
        private static void Stone(TreeModel t, int seed, Vector3 at, Vector3 size, int level, bool broken, float sharp, float mossy, float iron)
        {
            const int cuts = 13;
            var planes = new Vector4[cuts];
            for (int i = 0; i < cuts; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / cuts, a = i * 2.39996f + Roll(seed, i, 61) * 1.6f, flat = MathF.Sqrt(1f - y * y);
                planes[i] = new Vector4(flat * MathF.Cos(a), y, flat * MathF.Sin(a), Roll(seed, i, 62, 0.62f, 0.95f));
            }
            Vector3 At(float turn, float rise)
            {
                float a = turn * 6.2831853f, e = (rise - 0.5f) * MathF.PI;
                var d = new Vector3(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(a) * MathF.Cos(e));
                // The smallest of the planes, with the corners rounded off.
                float near = 0f;
                foreach (Vector4 p in planes) near += MathF.Pow(MathF.Max(0f, (d.X * p.X + d.Y * p.Y + d.Z * p.Z) / p.W), sharp);
                float r = MathF.Pow(near, -1f / sharp);
                r *= 1f + 0.12f * TextureSynth.Fbm(d.X * 0.25f + 0.5f + d.Y * 0.11f, d.Z * 0.25f + 0.5f, 10, 4, seed);
                Vector3 q = d * r * size;
                q.Y += size.Y * 0.5f;
                if (broken) q.Y = MathF.Min(q.Y, size.Y * (iron > 0f ? 0.62f : 0.42f) + 0.12f * TextureSynth.Fbm(q.X * 0.4f + 0.5f, q.Z * 0.4f + 0.5f, 6, 2, seed + 5));
                return q + at;
            }
            int around = level == 0 ? iron > 0f ? 52 : 40 : 14, up = level == 0 ? iron > 0f ? 28 : 22 : 8, first = t.Bark.Points.Count;
            // The sheet lies on it from four sides, so its grain runs level all around, and once more from above: wound round to
            // the very top it would run together in a star there. Both have the row where they meet.
            int crown = (up * 2 + 1) / 3;
            for (int k = 0; k <= up + 1; k++)
                for (int i = 0; i <= around; i++)
                {
                    int j = k > crown ? k - 1 : k;
                    float turn = i / (float)around, rise = Mix(0.12f, 1f, j / (float)up);
                    Vector3 p = At(turn, rise), n = Unit(Vector3.Cross(At(turn, MathF.Min(0.995f, rise + 0.02f)) - At(turn, rise - 0.02f), At(turn + 0.012f, MathF.Min(0.98f, rise)) - At(turn - 0.012f, MathF.Min(0.98f, rise))), Up);
                    if (j == up) n = Unit(new Vector3(0f, 1f, 0f), Up);
                    float moss = mossy <= 0f ? 0f : mossy * Smooth(0.12f, 1.05f, n.Y * 0.85f + 0.12f + 1.25f * TextureSynth.Fbm(p.X * 0.22f + 0.5f, p.Z * 0.22f + p.Y * 0.1f, 9, 4, seed + 9) + 0.3f * (Roll(seed, i * 37 + j, 68) - 0.5f)), tone = Roll(seed, 0, 63, 0.88f, 1.1f);
                    var colour = new Vector3(tone * Mix(1f, 0.44f, moss), tone * Mix(1f, 0.53f, moss), tone * Mix(1f, 0.2f, moss));
                    if (iron > 0f)
                    {
                        // The veins run through the block on a slant; water has carried their rust down its sides.
                        float vein = MathF.Abs(TextureSynth.Fbm(p.X * 0.2f + p.Y * 0.16f + 0.5f, p.Z * 0.2f + 0.5f, 6, 4, seed + 21)), run = TextureSynth.Fbm(p.X * 0.35f + 0.5f, p.Z * 0.35f + 0.5f, 8, 3, seed + 22);
                        colour = Vector3.Lerp(colour, new Vector3(0.78f, 0.36f, 0.16f) * tone, Smooth(-0.12f, 0.35f, run) * 0.75f);
                        colour = Vector3.Lerp(colour, new Vector3(0.36f, 0.25f, 0.22f) * tone, Smooth(0.07f, 0.02f, vein) * 0.85f);
                    }
                    t.Bark.Add(p, n, new Vector4(colour, Mix(0.4f, 1f, Smooth(-0.1f, size.Y * 0.5f, p.Y))), k > crown ? new Vector3(p.X * 0.9f + 0.3f, p.Z * 0.9f, StoneBark) : new Vector3(turn * 4f, p.Y * 1.2f + MathF.Max(0f, n.Y) * 0.6f * (1f - rise), StoneBark), Vector2.Zero);
                }
            for (int j = 0; j <= up; j++)
                for (int i = 0; i < around; i++)
                {
                    if (j == crown) break;
                    int a = first + j * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    Vector3 o = t.Bark.Normals[a] + t.Bark.Normals[d];
                    t.Bark.Face(a, c, b, o);
                    t.Bark.Face(b, c, d, o);
                }
            // At its foot lies what the frost has split off, or the pieces nobody took.
            int shed = level == 0 ? 8 : broken ? 5 : 3;
            for (int i = 0; i < shed; i++)
            {
                float a = i * 2.39996f + Roll(seed, i, 69), r = Roll(seed, i, 70, 0.05f, 0.17f) * (broken ? 1.35f : level == 0 ? 1f : 1.3f);
                Pebble(t.Bark, at + new Vector3(MathF.Cos(a) * size.X, 0f, MathF.Sin(a) * size.Z) * Roll(seed, i, 71, 0.92f, 1.3f), r, seed + 300 + i * 3, level, mossy * 0.5f);
            }
        }

        /// <summary>A small stone, half sunk in: worn, no two alike, <paramref name="moss"/> on its back.</summary>
        private static void Pebble(TreeMesh m, Vector3 at, float radius, int seed, int level, float moss)
        {
            int around = level == 0 ? 9 : 6, up = level == 0 ? 4 : 3, first = m.Points.Count;
            float turn = Roll(seed, 1, 133) * 6.283f, flat = Roll(seed, 2, 133, 0.5f, 0.85f), wide = Roll(seed, 3, 133, 0.7f, 1f), tone = Roll(seed, 4, 133, 0.62f, 1f), warm = Roll(seed, 5, 133, 0.94f, 1.08f);
            Vector3 ahead = Flat(turn), aside = Flat(turn + 1.5708f);
            Vector3 At(float a, float e)
            {
                var d = new Vector3(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(a) * MathF.Cos(e));
                float r = radius;
                for (int k = 0; k < 6; k++)
                {
                    // Broken faces, their corners worn off.
                    var n = Unit(new Vector3(Roll(seed, k, 134) - 0.5f, Roll(seed, k, 135) * 0.8f - 0.2f, Roll(seed, k, 136) - 0.5f), Up);
                    float over = Vector3.Dot(d, n) - Roll(seed, k, 137, 0.62f, 0.86f);
                    if (over > 0f) r *= 1f - over * 0.85f;
                }
                return at + (ahead * d.X + aside * (d.Z * wide)) * r + Up * (d.Y * r * flat);
            }
            for (int j = 0; j <= up; j++)
                for (int i = 0; i <= around; i++)
                {
                    float a = i % around * 6.2831853f / around, e = Mix(-0.35f, 1.5708f, j / (float)up);
                    Vector3 p = At(a, e), n = Unit(Vector3.Cross(At(a, MathF.Min(1.55f, e + 0.12f)) - At(a, e - 0.12f), At(a + 0.12f, MathF.Min(1.5f, e)) - At(a - 0.12f, MathF.Min(1.5f, e))), Up);
                    if (n.Y < 0f && j == up) n = Up;
                    float green = moss * Smooth(0.35f, 0.95f, n.Y + 0.5f * (Roll(seed, i * 7 + j, 138) - 0.5f));
                    m.Add(p, n, new Vector4(tone * warm * Mix(1f, 0.52f, green), tone * Mix(1f, 0.62f, green), tone / warm * Mix(1f, 0.26f, green), Mix(0.35f, 1f, Smooth(-0.1f, 0.8f, (p.Y - at.Y) / (radius * flat)))), new Vector3(i * 2f / around, j * radius * 0.6f + Roll(seed, 6, 133), StoneBark), Vector2.Zero);
                }
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = first + j * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    Vector3 o = m.Normals[a] + m.Normals[d];
                    m.Face(a, c, b, o);
                    if (j < up - 1) m.Face(b, c, d, o);
                }
        }

        /// <summary>
        /// Where a tree is cut: the middle of the cut, how far its rim and the foot of the stump reach from there. The trunk is the
        /// first stem of the mesh; its rows all have as many points as lie on the first ring. Rows of them stand below the cut.
        /// </summary>
        public static TreeCut CutOf(TreeKind kind, int variant, TreeMesh whole)
        {
            var c = new TreeCut { Seed = 7700 + (int)kind * 91 + variant * 17, Row = 1, Rows = 1 };
            float cut = 0.42f + 0.12f * Roll(c.Seed, 1);
            while (whole.Uvs[c.Row].Y < 1e-4f && c.Row < 40) c.Row++;
            while (c.Rows * c.Row < whole.Points.Count && whole.Points[c.Rows * c.Row].Y < cut) c.Rows++;
            c.Share = Clamp01((cut - whole.Points[(c.Rows - 1) * c.Row].Y) / MathF.Max(0.01f, whole.Points[c.Rows * c.Row].Y - whole.Points[(c.Rows - 1) * c.Row].Y));
            c.Middle.Y = cut;
            for (int k = 0; k < c.Row - 1; k++)
            {
                Vector3 p = c.Rim(whole, k);
                c.Middle.X += p.X / (c.Row - 1);
                c.Middle.Z += p.Z / (c.Row - 1);
            }
            for (int i = 0; i < c.Rows * c.Row + c.Row; i++)
            {
                bool rim = i >= c.Rows * c.Row;
                Vector3 p = rim ? c.Rim(whole, i - c.Rows * c.Row) : whole.Points[i];
                float out2 = (p.X - c.Middle.X) * (p.X - c.Middle.X) + (p.Z - c.Middle.Z) * (p.Z - c.Middle.Z);
                if (rim) c.Radius = MathF.Max(c.Radius, MathF.Sqrt(out2));
                c.Foot = MathF.Max(c.Foot, MathF.Sqrt(out2));
            }
            return c;
        }

        /// <summary>The stump a felled tree leaves: the foot of the very trunk that stood there, cut through, with a torn hinge.</summary>
        public static TreeModel CutStump(TreeKind kind, int variant)
        {
            TreeMesh whole = Grow(kind, variant, 0).Bark;
            var t = new TreeModel();
            TreeCut cut = CutOf(kind, variant, whole);
            int row = cut.Row, rows = cut.Rows;
            for (int r = 0; r <= rows; r++)
                for (int k = 0; k < row; k++)
                {
                    int i = r * row + k, below = i - row;
                    bool rim = r == rows;
                    Vector3 p = rim ? cut.Rim(whole, k) : whole.Points[i], uv = rim ? Vector3.Lerp(whole.Uvs[below], whole.Uvs[i], cut.Share) : whole.Uvs[i];
                    Vector4 c = whole.Colours[i];
                    t.Bark.Add(p, whole.Normals[i], new Vector4(c.X, c.Y, c.Z, Mix(0.6f, 1f, Clamp01(p.Y / cut.Middle.Y))), uv, Vector2.Zero);
                    if (r == 0 || k == 0) continue;
                    int here = r * row + k;
                    Vector3 o = whole.Normals[i];
                    t.Bark.Face(here - row - 1, here - 1, here - row, o);
                    t.Bark.Face(here - row, here - 1, here, o);
                }
            Sawn(t.Bark, kind, cut, rows * row, true);
            t.Measure();
            return t;
        }

        /// <summary>What falls: the wood of a grown tree from the cut upwards, in the place it stood, with the sawn face below.</summary>
        public static TreeModel CutTrunk(TreeKind kind, int variant, TreeMesh whole)
        {
            var t = new TreeModel();
            TreeCut cut = CutOf(kind, variant, whole);
            int row = cut.Row, first = cut.Rows * row;
            for (int k = 0; k < row; k++)
                t.Bark.Add(cut.Rim(whole, k), whole.Normals[first + k], whole.Colours[first + k], Vector3.Lerp(whole.Uvs[first - row + k], whole.Uvs[first + k], cut.Share), whole.Sway[first + k]);
            // Everything after the foot moves down in the list: the trunk above the cut, and every bough, also one that hangs down to the
            // ground: its needles come along as well.
            var now = new int[whole.Points.Count];
            for (int i = 0; i < now.Length; i++)
                now[i] = i < first ? -1 : t.Bark.Add(whole.Points[i], whole.Normals[i], whole.Colours[i], whole.Uvs[i], whole.Sway[i], whole.Feet[i], whole.Ways[i]);
            for (int k = 1; k < row; k++)
            {
                t.Bark.Face(k - 1, now[first + k - 1], k, whole.Normals[first + k]);
                t.Bark.Face(k, now[first + k - 1], now[first + k], whole.Normals[first + k]);
            }
            for (int i = 0; i < whole.Triangles.Count; i += 3)
            {
                int a = now[whole.Triangles[i]], b = now[whole.Triangles[i + 1]], c = now[whole.Triangles[i + 2]];
                if (a < 0 || b < 0 || c < 0) continue;
                t.Bark.Triangles.Add(a);
                t.Bark.Triangles.Add(b);
                t.Bark.Triangles.Add(c);
            }
            Sawn(t.Bark, kind, cut, 0, false);
            t.Measure();
            return t;
        }

        // Rings of the year, pale outside and dark at the heart; on the stump with the hinge the saw left standing. edge: the first point of the rim.
        private static void Sawn(TreeMesh m, TreeKind kind, in TreeCut cut, int edge, bool stump)
        {
            const int circles = 9;
            int top = m.Points.Count, row = cut.Row, seed = cut.Seed;
            Vector3 middle = cut.Middle, up = stump ? Up : -Up;
            for (int c = 0; c <= circles; c++)
                for (int k = 0; k < row; k++)
                {
                    float s = 1f - c / (float)circles;
                    Vector3 rim = m.Points[edge + k], p = Vector3.Lerp(middle, rim, s * 0.985f);
                    float across = (p.X - middle.X) / MathF.Max(0.05f, MathF.Abs(rim.X - middle.X) + 0.05f), hinge = !stump ? 0f : MathF.Exp(-MathF.Pow((p.Z - middle.Z) * 14f, 2f)) * (0.03f + 0.11f * Roll(seed, k + c * 31, 71) * Roll(seed, k, 72));
                    p.Y = middle.Y + up.Y * 0.004f + hinge * (c == 0 ? 0.3f : 1f);
                    float ring = (c & 1) == 0 ? 1f : 0.8f, tone = c == 0 ? 0.55f : Mix(0.72f, 1.12f, s) * ring * Mix(0.94f, 1.05f, 0.5f + 0.5f * across);
                    bool pale = kind == TreeKind.Birch;
                    var wood = new Vector4(tone * (pale ? 2f : 1.95f), tone * (pale ? 1.62f : 1.42f), tone * (pale ? 1.2f : 0.92f), 1f);
                    m.Add(p, Unit(up + new Vector3(Roll(seed, c * 13 + k, 73) - 0.5f, 0f, Roll(seed, c * 13 + k, 74) - 0.5f) * 0.25f, up), wood, new Vector3(k / (float)(row - 1) * 2f, s * 0.24f, DeadBark), Vector2.Zero);
                    if (c == 0 || k == 0) continue;
                    int here = top + c * row + k;
                    m.Face(here - row - 1, here - 1, here - row, up);
                    m.Face(here - row, here - 1, here, up);
                }
        }
    }

    /// <summary>Where a trunk is cut through, in the measure of the grown tree (<see cref="TreeForge.CutOf"/>).</summary>
    public struct TreeCut
    {
        public Vector3 Middle;
        /// <summary>How far from the middle the rim of the cut reaches, and the foot of the stump on the ground.</summary>
        public float Radius, Foot;
        internal float Share;
        internal int Seed, Row, Rows;

        /// <summary>A point on the rim: between the last row below the cut and the first above it.</summary>
        internal Vector3 Rim(TreeMesh whole, int k)
        {
            Vector3 p = Vector3.Lerp(whole.Points[(Rows - 1) * Row + k], whole.Points[Rows * Row + k], Share);
            p.Y = Middle.Y;
            return p;
        }
    }
}
