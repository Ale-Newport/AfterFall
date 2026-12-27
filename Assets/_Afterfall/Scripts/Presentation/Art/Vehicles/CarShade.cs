using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// How much of the sky each corner of a vehicle sees: the vehicle is filled into a coarse grid of cells, and from every
    /// corner a few looks go out through it. Gives the wells, the gaps and the cabin their depth without costing a frame.
    /// </summary>
    internal static class CarShade
    {
        private const int Looks = 14;
        private static readonly Vector3[] Ways = Spread();

        /// <summary>
        /// Shades every mesh by all of them together, standing on the ground (or hanging free), and marks by the sign of its rust
        /// what rain does not reach; what is marked already stays so.
        /// </summary>
        public static void Bake(IReadOnlyList<CarMesh> meshes, float cell, bool ground)
        {
            Vector3 low = new Vector3(float.MaxValue), high = new Vector3(float.MinValue);
            foreach (CarMesh m in meshes)
            {
                if (m.Empty) continue;
                m.Bounds(out Vector3 l, out Vector3 h);
                low = Vector3.Min(low, l);
                high = Vector3.Max(high, h);
            }
            low -= new Vector3(cell * 2f);
            high += new Vector3(cell * 2f);
            int nx = (int)((high.X - low.X) / cell) + 1, ny = (int)((high.Y - low.Y) / cell) + 1, nz = (int)((high.Z - low.Z) / cell) + 1;
            // What stops light, and what stops rain: panes do the one and not the other.
            bool[] full = new bool[nx * ny * nz], over = new bool[ground ? nx * ny * nz : 0];
            void Fill(bool[] grid, CarMesh m, List<int> faces)
            {
                for (int t = 0; t < faces.Count; t += 3)
                {
                    Vector3 a = m.Vertices[faces[t]].P, b = m.Vertices[faces[t + 1]].P - a, c = m.Vertices[faces[t + 2]].P - a;
                    int n = (int)(MathF.Sqrt(MathF.Max(b.LengthSquared(), MathF.Max(c.LengthSquared(), (b - c).LengthSquared()))) / (cell * 0.7f)) + 1;
                    for (int i = 0; i <= n; i++)
                        for (int j = 0; j <= n - i; j++)
                        {
                            Vector3 q = (a + b * (i / (float)n) + c * (j / (float)n) - low) / cell;
                            grid[((int)q.Z * ny + (int)q.Y) * nx + (int)q.X] = true;
                        }
                }
            }
            foreach (CarMesh m in meshes)
            {
                Fill(full, m, m.Solid);
                if (ground) Fill(over, m, m.Glass);
            }
            for (int i = 0; i < over.Length; i++) over[i] |= full[i];
            // Straight up from a hand's breadth before the spot.
            bool Roofed(CarVertex v)
            {
                Vector3 q = (v.P + v.N * (cell * 1.6f) - low) / cell;
                int x = (int)q.X, z = (int)q.Z;
                if (q.X < 0f || q.Z < 0f || x >= nx || z >= nz) return false;
                for (int y = Math.Max(0, (int)q.Y + 2); y < ny; y++)
                    if (over[(z * ny + y) * nx + x]) return true;
                return false;
            }
            foreach (CarMesh m in meshes)
            {
                List<CarVertex> vertices = m.Vertices;
                for (int i = 0; i < vertices.Count; i++)
                {
                    CarVertex v = vertices[i];
                    Vector3 n = v.N, u = Vector3.Normalize(Vector3.Cross(n, MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX)), w = Vector3.Cross(n, u);
                    float hidden = 0f;
                    for (int k = 0; k < Looks; k++)
                    {
                        Vector3 d = u * Ways[k].X + n * Ways[k].Y + w * Ways[k].Z;
                        float at = cell * 1.3f;
                        for (int step = 0; step < 11; step++)
                        {
                            Vector3 p = v.P + n * (cell * 0.35f) + d * at;
                            if (ground && p.Y < 0f)
                            {
                                hidden += 0.55f;
                                break;
                            }
                            Vector3 q = (p - low) / cell;
                            int x = (int)q.X, y = (int)q.Y, z = (int)q.Z;
                            if (q.X < 0f || q.Y < 0f || q.Z < 0f || x >= nx || y >= ny || z >= nz) break;
                            if (full[(z * ny + y) * nx + x])
                            {
                                hidden += 1f - 0.45f * step / 11f;
                                break;
                            }
                            at += cell * (1f + step * 0.22f);
                        }
                    }
                    float open = 1f - hidden / Looks;
                    // The linings and seats of a cabin throw light at each other; under the car nothing does.
                    float least = v.K.X == (float)CarStuff.Trim || v.K.X == (float)CarStuff.Cloth || v.K.X == (float)CarStuff.Dial ? 0.36f : 0.06f;
                    v.C.W *= least + (1f - least) * MathF.Pow(open, 1.15f);
                    if (ground) v.K.Z = v.K.Z < 0f || Roofed(v) ? -MathF.Max(0.02f, MathF.Abs(v.K.Z)) : MathF.Abs(v.K.Z);
                    vertices[i] = v;
                }
            }
        }

        /// <summary>Ways to look over half a ball, more of them straight up.</summary>
        private static Vector3[] Spread()
        {
            var ways = new Vector3[Looks];
            for (int i = 0; i < Looks; i++)
            {
                float y = MathF.Sqrt(1f - (i + 0.5f) / Looks * 0.94f), r = MathF.Sqrt(1f - y * y), a = i * 2.399963f;
                ways[i] = new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r);
            }
            return ways;
        }
    }
}
