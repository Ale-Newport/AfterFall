using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// Pictures of every tree of <see cref="TreeForge"/> from four sides, for the cards that stand for it far away. They
    /// are drawn from the very models they replace, so shape, size and colour agree. Red is how light a spot is (deep in
    /// the crown it is dark), green its slope across the card, blue whether it is wood, alpha its cover.
    /// </summary>
    public sealed class StandInSheet
    {
        public const int CellWidth = 128, CellHeight = 256, Across = 16, Sides = 4, Width = CellWidth * Across, Height = CellHeight * (TreeForge.Shapes * Sides / Across);
        private const int Finer = 3;

        /// <summary>Half the width and the height of each shape in metres.</summary>
        public readonly float[] HalfWidths = new float[TreeForge.Shapes], Heights = new float[TreeForge.Shapes];
        /// <summary>Mean colours of each shape's leaves and wood (linear).</summary>
        public readonly Vector3[] Leaf = new Vector3[TreeForge.Shapes], Wood = new Vector3[TreeForge.Shapes];
        /// <summary>RGBA mip levels.</summary>
        public byte[][] Levels { get; private set; }

        public static StandInSheet Draw(byte[][] sprays, BarkSheet bark)
        {
            var sheet = new StandInSheet();
            var all = new Vector4[Width * Height];
            Parallel.For(0, TreeForge.Shapes, s =>
            {
                TreeForge.ShapeAt(s, out TreeKind kind, out int variant);
                TreeModel t = TreeForge.Grow(kind, variant, 0);
                sheet.Heights[s] = t.Height + 0.1f;
                sheet.HalfWidths[s] = t.Radius * 0.94f;
                sheet.Measure(s, t, sprays, bark);
                for (int side = 0; side < Sides; side++) sheet.Picture(all, s, side, t, sprays, bark);
            });
            sheet.Levels = Shrink(all);
            return sheet;
        }

        // ---------------------------------------------------------------- drawing

        private struct Spot
        {
            public float Depth, Light, Slope, Wood;
        }

        private static float Bright(Vector3 c) => c.X * 0.3f + c.Y * 0.59f + c.Z * 0.11f;

        private void Measure(int s, TreeModel t, byte[][] sprays, BarkSheet bark)
        {
            Vector3 leaf = Vector3.Zero, wood = Vector3.Zero;
            foreach (Vector4 c in t.Crown.Colours) leaf += new Vector3(c.X, c.Y, c.Z);
            foreach (Vector4 c in t.Bark.Colours) wood += new Vector3(c.X, c.Y, c.Z);
            Leaf[s] = leaf / Math.Max(1, t.Crown.Colours.Count);
            int kind = (int)MathF.Round(t.Bark.Uvs[0].Z);
            Wood[s] = wood / t.Bark.Colours.Count * Vector3.Lerp(BarkSheet.Deep[kind], BarkSheet.Ridge[kind], kind == TreeForge.BirchBark ? 0.85f : 0.5f);
        }

        private void Picture(Vector4[] all, int s, int side, TreeModel t, byte[][] sprays, BarkSheet bark)
        {
            const int w = CellWidth * Finer, h = CellHeight * Finer;
            var spots = new Spot[w * h];
            for (int i = 0; i < spots.Length; i++) spots[i].Depth = float.MinValue;
            float a = side * MathF.PI * 0.5f;
            var toward = new Vector3(MathF.Sin(a), 0f, MathF.Cos(a));
            var right = new Vector3(-toward.Z, 0f, toward.X);
            Mesh(spots, w, h, s, t.Bark, false, toward, right, sprays, bark);
            Mesh(spots, w, h, s, t.Crown, true, toward, right, sprays, bark);

            int cell = s * Sides + side, ox = cell % Across * CellWidth, oy = cell / Across * CellHeight;
            for (int y = 0; y < CellHeight; y++)
                for (int x = 0; x < CellWidth; x++)
                {
                    // Nothing may touch the border: the neighbours would show through in the small levels.
                    bool rim = x < 2 || x >= CellWidth - 2 || y >= CellHeight - 2;
                    float light = 0f, slope = 0f, wood = 0f, cover = 0f;
                    for (int j = 0; j < Finer; j++)
                        for (int i = 0; i < Finer; i++)
                        {
                            Spot p = spots[(y * Finer + j) * w + x * Finer + i];
                            if (p.Depth == float.MinValue) continue;
                            cover++;
                            light += p.Light;
                            slope += p.Slope;
                            wood += p.Wood;
                        }
                    float n = MathF.Max(1f, cover);
                    all[(oy + y) * Width + ox + x] = cover > 0f ? new Vector4(light / n, slope / n, wood / n, rim ? 0f : cover / (Finer * Finer)) : new Vector4(0.4f, 0f, 0f, 0f);
                }
        }

        private void Mesh(Spot[] spots, int w, int h, int s, TreeMesh m, bool leaves, Vector3 toward, Vector3 right, byte[][] sprays, BarkSheet bark)
        {
            float half = HalfWidths[s], high = Heights[s], mean = MathF.Max(0.001f, Bright(leaves ? Leaf[s] : Wood[s]));
            List<int> tri = m.Triangles;
            for (int i = 0; i < tri.Count; i += 3)
            {
                int ia = tri[i], ib = tri[i + 1], ic = tri[i + 2];
                Vector3 pa = m.Points[ia], pb = m.Points[ib], pc = m.Points[ic], face = Vector3.Cross(pb - pa, pc - pa);
                float facing = Vector3.Dot(face, toward) / MathF.Max(1e-9f, face.Length());
                if (!leaves && facing < 0f || MathF.Abs(facing) < 0.06f) continue;
                float ax = (Vector3.Dot(pa, right) / half * 0.5f + 0.5f) * w, bx = (Vector3.Dot(pb, right) / half * 0.5f + 0.5f) * w, cx = (Vector3.Dot(pc, right) / half * 0.5f + 0.5f) * w;
                float ay = pa.Y / high * h, by = pb.Y / high * h, cy = pc.Y / high * h, area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay);
                if (MathF.Abs(area) < 1e-6f) continue;
                int x0 = Math.Max(0, (int)MathF.Floor(MathF.Min(ax, MathF.Min(bx, cx)))), x1 = Math.Min(w - 1, (int)MathF.Ceiling(MathF.Max(ax, MathF.Max(bx, cx))));
                int y0 = Math.Max(0, (int)MathF.Floor(MathF.Min(ay, MathF.Min(by, cy)))), y1 = Math.Min(h - 1, (int)MathF.Ceiling(MathF.Max(ay, MathF.Max(by, cy))));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f, w1 = ((px - ax) * (cy - ay) - (cx - ax) * (py - ay)) / area, w2 = ((bx - ax) * (py - ay) - (px - ax) * (by - ay)) / area, w0 = 1f - w1 - w2;
                        if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                        Vector3 p = pa * w0 + pb * w1 + pc * w2;
                        float depth = Vector3.Dot(p, toward);
                        ref Spot spot = ref spots[y * w + x];
                        if (depth <= spot.Depth) continue;
                        Vector3 uv = m.Uvs[ia] * w0 + m.Uvs[ib] * w1 + m.Uvs[ic] * w2;
                        Vector4 c = m.Colours[ia] * w0 + m.Colours[ib] * w1 + m.Colours[ic] * w2;
                        Vector3 n = m.Normals[ia] * w0 + m.Normals[ib] * w1 + m.Normals[ic] * w2;
                        float light = Bright(new Vector3(c.X, c.Y, c.Z));
                        if (leaves)
                        {
                            const int level = 3;
                            int lw = LeafAtlas.Size >> level, lh = LeafAtlas.High >> level, k = (Math.Clamp((int)(uv.Y * lh), 0, lh - 1) * lw + Math.Clamp((int)(uv.X * lw), 0, lw - 1)) * 4;
                            if (sprays[level][k + 3] / 255f < LeafAtlas.Cutoff) continue;
                            light *= sprays[level][k] / 255f * 1.6f;
                        }
                        else
                        {
                            bark.Sample((int)MathF.Round(uv.Z), uv.X, uv.Y, 60f, out Vector3 albedo, out _);
                            light *= Bright(albedo);
                        }
                        spot.Depth = depth;
                        spot.Light = Math.Clamp(0.5f * light / mean * (0.55f + 0.45f * c.W), 0f, 1f);
                        spot.Slope = Math.Clamp(Vector3.Dot(n, right) / MathF.Max(1e-4f, n.Length()), -1f, 1f);
                        spot.Wood = leaves ? 0f : 1f;
                    }
            }
        }

        // ---------------------------------------------------------------- smaller levels

        private static byte[][] Shrink(Vector4[] level)
        {
            const int cells = TreeForge.Shapes * Sides;
            var full = new float[cells];
            for (int c = 0; c < cells; c++) full[c] = Share(level, Width, c, 1f);
            bool[] rows = Rows(level);
            var bytes = new List<byte[]>();
            for (int w = Width, h = Height, k = 0; k < 7; k++, w /= 2, h /= 2)
            {
                var b = new byte[w * h * 4];
                int cw = w / Across, ch = cw * 2;
                for (int c = 0; c < cells; c++)
                {
                    float scale = 1f;
                    if (k > 0)
                    {
                        float lo = 0.5f, hi = 8f;
                        for (int i = 0; i < 12; i++)
                        {
                            scale = (lo + hi) * 0.5f;
                            if (Share(level, w, c, scale) < full[c]) lo = scale;
                            else hi = scale;
                        }
                    }
                    for (int y = c / Across * ch; y < (c / Across + 1) * ch; y++)
                        for (int x = c % Across * cw; x < (c % Across + 1) * cw; x++)
                        {
                            Vector4 p = level[y * w + x];
                            int o = (y * w + x) * 4;
                            b[o] = Byte(p.X);
                            b[o + 1] = Byte(p.Y * 0.5f + 0.5f);
                            b[o + 2] = Byte(p.Z);
                            b[o + 3] = Byte(p.W * scale);
                        }
                    if (k > 0) HoldTogether(b, level, w, c, k, rows);
                }
                bytes.Add(b);
                var half = new Vector4[w / 2 * (h / 2)];
                for (int y = 0; y < h / 2; y++)
                    for (int x = 0; x < w / 2; x++)
                    {
                        Vector4 sum = Vector4.Zero;
                        float cover = 0f, light = 0f, slope = 0f, wood = 0f;
                        for (int j = 0; j < 2; j++)
                            for (int i = 0; i < 2; i++)
                            {
                                Vector4 p = level[(2 * y + j) * w + 2 * x + i];
                                float a = p.W + 0.001f;
                                cover += p.W;
                                sum += new Vector4(p.X * a, p.Y * a, p.Z * a, a);
                            }
                        light = sum.X / sum.W;
                        slope = sum.Y / sum.W;
                        wood = sum.Z / sum.W;
                        half[y * (w / 2) + x] = new Vector4(light, slope, wood, cover * 0.25f);
                    }
                level = half;
            }
            return bytes.ToArray();
        }

        /// <summary>Which rows of each picture show anything of the tree, at full size.</summary>
        private static bool[] Rows(Vector4[] level)
        {
            var rows = new bool[TreeForge.Shapes * Sides * CellHeight];
            for (int c = 0; c < TreeForge.Shapes * Sides; c++)
                for (int y = 0; y < CellHeight; y++)
                    for (int x = 0; x < CellWidth && !rows[c * CellHeight + y]; x++)
                        rows[c * CellHeight + y] = level[(c / Across * CellHeight + y) * Width + c % Across * CellWidth + x].W >= LeafAtlas.Cutoff;
            return rows;
        }

        /// <summary>
        /// A trunk thinner than a pixel of a smaller level would be cut away and leave its crown in the air: where the tree has
        /// something at this height, the pixel with the most of it stays.
        /// </summary>
        private static void HoldTogether(byte[] b, Vector4[] level, int w, int cell, int k, bool[] rows)
        {
            int cw = CellWidth >> k, ch = CellHeight >> k, tall = 1 << k;
            for (int y = 0; y < ch; y++)
            {
                int shown = 0, most = -1;
                for (int i = 0; i < tall; i++)
                    if (rows[cell * CellHeight + y * tall + i]) shown++;
                if (shown * 2 < tall) continue;
                float best = 0f;
                bool there = false;
                for (int x = 0; x < cw; x++)
                {
                    int at = (cell / Across * ch + y) * w + cell % Across * cw + x;
                    there |= b[at * 4 + 3] / 255f >= LeafAtlas.Cutoff;
                    if (level[at].W <= best) continue;
                    best = level[at].W;
                    most = at;
                }
                if (!there && most >= 0) b[most * 4 + 3] = 255;
            }
        }

        private static float Share(Vector4[] level, int w, int cell, float scale)
        {
            int cw = w / Across, ch = cw * 2, n = 0;
            for (int y = cell / Across * ch; y < (cell / Across + 1) * ch; y++)
                for (int x = cell % Across * cw; x < (cell % Across + 1) * cw; x++)
                    if (level[y * w + x].W * scale >= LeafAtlas.Cutoff) n++;
            return (float)n / (cw * ch);
        }

        private static byte Byte(float x) => (byte)(Math.Clamp(x, 0f, 1f) * 255f + 0.5f);
    }
}
