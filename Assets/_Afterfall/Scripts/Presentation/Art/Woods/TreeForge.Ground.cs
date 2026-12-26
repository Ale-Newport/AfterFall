using System;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    // Boulders with moss on their backs, and what is left standing of a felled tree.
    public static partial class TreeForge
    {
        // A block of stone worn round at its corners: a ball cut by a dozen planes.
        private static void Boulder(TreeModel t, int seed, int v, int level, bool broken)
        {
            var size = v == 0 ? new Vector3(0.95f, 0.72f, 0.8f) : v == 1 ? new Vector3(1.25f, 0.55f, 0.95f) : new Vector3(0.7f, 0.86f, 0.74f);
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
                foreach (Vector4 p in planes) near += MathF.Pow(MathF.Max(0f, (d.X * p.X + d.Y * p.Y + d.Z * p.Z) / p.W), 22f);
                float r = MathF.Pow(near, -1f / 22f);
                r *= 1f + 0.12f * TextureSynth.Fbm(d.X * 0.25f + 0.5f + d.Y * 0.11f, d.Z * 0.25f + 0.5f, 10, 4, seed);
                Vector3 q = d * r * size;
                q.Y += size.Y * 0.5f;
                if (broken) q.Y = MathF.Min(q.Y, size.Y * 0.42f + 0.12f * TextureSynth.Fbm(q.X * 0.4f + 0.5f, q.Z * 0.4f + 0.5f, 6, 2, seed + 5));
                return q;
            }
            int around = level == 0 ? 40 : 14, up = level == 0 ? 22 : 8, first = t.Bark.Points.Count;
            for (int j = 0; j <= up; j++)
                for (int i = 0; i <= around; i++)
                {
                    float turn = i / (float)around, rise = Mix(0.12f, 1f, j / (float)up);
                    Vector3 p = At(turn, rise), n = Unit(Vector3.Cross(At(turn, MathF.Min(0.995f, rise + 0.02f)) - At(turn, rise - 0.02f), At(turn + 0.012f, MathF.Min(0.98f, rise)) - At(turn - 0.012f, MathF.Min(0.98f, rise))), Up);
                    if (j == up) n = Unit(new Vector3(0f, 1f, 0f), Up);
                    float moss = broken ? 0f : Smooth(0.12f, 1.05f, n.Y * 0.85f + 0.12f + 1.25f * TextureSynth.Fbm(p.X * 0.22f + 0.5f, p.Z * 0.22f + p.Y * 0.1f, 9, 4, seed + 9) + 0.3f * (Roll(seed, i * 37 + j, 68) - 0.5f)), tone = Roll(seed, 0, 63, 0.88f, 1.1f);
                    // The sheet lies on it from four sides, so its grain runs level all around.
                    t.Bark.Add(p, n, new Vector4(tone * Mix(1f, 0.44f, moss), tone * Mix(1f, 0.53f, moss), tone * Mix(1f, 0.2f, moss), Mix(0.4f, 1f, Smooth(-0.1f, size.Y * 0.5f, p.Y))), new Vector3(turn * 4f, p.Y * 1.2f + MathF.Max(0f, n.Y) * 0.6f * (1f - rise), StoneBark), Vector2.Zero);
                }
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = first + j * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    Vector3 o = t.Bark.Normals[a] + t.Bark.Normals[d];
                    t.Bark.Face(a, c, b, o);
                    t.Bark.Face(b, c, d, o);
                }
            // What the frost has split off it lies at its foot.
            if (!broken)
            {
                int shed = level == 0 ? 8 : 3;
                for (int i = 0; i < shed; i++)
                {
                    float a = i * 2.39996f + Roll(seed, i, 69), r = Roll(seed, i, 70, 0.05f, 0.17f) * (level == 0 ? 1f : 1.3f);
                    Pebble(t.Bark, new Vector3(MathF.Cos(a) * size.X, 0f, MathF.Sin(a) * size.Z) * Roll(seed, i, 71, 0.92f, 1.3f), r, seed + 300 + i * 3, level, 0.5f);
                }
                return;
            }
            // Pieces nobody took.
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.1f + Roll(seed, i, 64), r = Roll(seed, i, 65, 0.09f, 0.2f);
                Vector3 c = Flat(a) * (size.X * Roll(seed, i, 66, 0.95f, 1.35f)) + Up * (r * 0.35f);
                int f = t.Bark.Points.Count;
                Vector3[] ends = { Up, -Up, Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ };
                for (int y = 0; y < 2; y++)
                    for (int x = 2; x < 4; x++)
                        for (int z = 4; z < 6; z++)
                        {
                            Vector3 o = Unit(ends[y] + ends[x] + ends[z], Up);
                            foreach (int e in new[] { y, x, z }) t.Bark.Add(c + ends[e] * r * (0.75f + 0.5f * Roll(seed + i, e, 67)), o, new Vector4(1.1f, 1.08f, 1.05f, 0.9f), new Vector3((e & 3) * 0.12f, e * 0.07f, StoneBark), Vector2.Zero);
                            t.Bark.Face(f, f + 1, f + 2, o);
                            f += 3;
                        }
            }
        }

        /// <summary>The stump a felled tree leaves: the foot of the very trunk that stood there, cut through, with a torn hinge.</summary>
        public static TreeModel CutStump(TreeKind kind, int variant)
        {
            TreeMesh whole = Grow(kind, variant, 0).Bark;
            var t = new TreeModel();
            int seed = 7700 + (int)kind * 91 + variant * 17;
            float cut = 0.42f + 0.12f * Roll(seed, 1);
            // The trunk is the first stem of the mesh; its rows all have as many points as lie on the first ring.
            int row = 1;
            while (whole.Uvs[row].Y < 1e-4f && row < 40) row++;
            int rows = 1;
            while (rows * row < whole.Points.Count && whole.Points[rows * row].Y < cut) rows++;
            float share = Clamp01((cut - whole.Points[(rows - 1) * row].Y) / MathF.Max(0.01f, whole.Points[rows * row].Y - whole.Points[(rows - 1) * row].Y));
            Vector3 middle = Vector3.Zero;
            for (int r = 0; r <= rows; r++)
                for (int k = 0; k < row; k++)
                {
                    int i = r * row + k, below = i - row;
                    bool rim = r == rows;
                    Vector3 p = rim ? Vector3.Lerp(whole.Points[below], whole.Points[i], share) : whole.Points[i], uv = rim ? Vector3.Lerp(whole.Uvs[below], whole.Uvs[i], share) : whole.Uvs[i];
                    if (rim) p.Y = cut;
                    if (rim && k < row - 1) middle += p / (row - 1);
                    Vector4 c = whole.Colours[i];
                    t.Bark.Add(p, whole.Normals[i], new Vector4(c.X, c.Y, c.Z, Mix(0.6f, 1f, Clamp01(p.Y / cut))), uv, Vector2.Zero);
                    if (r == 0 || k == 0) continue;
                    int here = r * row + k;
                    Vector3 o = whole.Normals[i];
                    t.Bark.Face(here - row - 1, here - 1, here - row, o);
                    t.Bark.Face(here - row, here - 1, here, o);
                }
            // Rings of the year, pale outside and dark at the heart, with the hinge the saw left standing.
            const int circles = 9;
            int top = t.Bark.Points.Count, edge = rows * row;
            for (int c = 0; c <= circles; c++)
                for (int k = 0; k < row; k++)
                {
                    float s = 1f - c / (float)circles;
                    Vector3 rim = t.Bark.Points[edge + k], p = Vector3.Lerp(middle, rim, s * 0.985f);
                    float across = (p.X - middle.X) / MathF.Max(0.05f, MathF.Abs(rim.X - middle.X) + 0.05f), hinge = MathF.Exp(-MathF.Pow((p.Z - middle.Z) * 14f, 2f)) * (0.03f + 0.11f * Roll(seed, k + c * 31, 71) * Roll(seed, k, 72));
                    p.Y = cut + 0.004f + hinge * (c == 0 ? 0.3f : 1f);
                    float ring = (c & 1) == 0 ? 1f : 0.8f, tone = c == 0 ? 0.55f : Mix(0.72f, 1.12f, s) * ring * Mix(0.94f, 1.05f, 0.5f + 0.5f * across);
                    bool pale = kind == TreeKind.Birch;
                    var wood = new Vector4(tone * (pale ? 2f : 1.95f), tone * (pale ? 1.62f : 1.42f), tone * (pale ? 1.2f : 0.92f), 1f);
                    t.Bark.Add(p, Unit(Up + new Vector3(Roll(seed, c * 13 + k, 73) - 0.5f, 0f, Roll(seed, c * 13 + k, 74) - 0.5f) * 0.25f, Up), wood, new Vector3(k / (float)(row - 1) * 2f, s * 0.24f, DeadBark), Vector2.Zero);
                    if (c == 0 || k == 0) continue;
                    int here = top + c * row + k;
                    t.Bark.Face(here - row - 1, here - 1, here - row, Up);
                    t.Bark.Face(here - row, here - 1, here, Up);
                }
            t.Measure();
            return t;
        }
    }
}
