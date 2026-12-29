using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Turns a <see cref="StreetPlan"/> into meshes, one pair per 128 m cell: the kerb stones and everything flat.
    /// Runs on a worker thread; only <see cref="Upload"/> touches Unity objects.
    /// </summary>
    internal static class StreetMesher
    {
        public const int CellsAcross = 4;
        public const float CellSize = WorldLayout.ChunkSize / CellsAcross;

        /// <summary>Metres at which paint, and dirt and litter, have faded away.</summary>
        public const float PaintReach = 440f, GrimeReach = 72f, IronReach = 110f;

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 Position;
            public uint Normal, Tangent;
            public Color32 Colour;
            public Vector2 Uv;
        }

        private static readonly VertexAttributeDescriptor[] Format =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        /// <summary>One mesh waiting for the main thread.</summary>
        internal sealed class Buffers
        {
            private Vertex[] _vertices = Array.Empty<Vertex>();
            private int[] _indices = Array.Empty<int>();
            private int _corners, _count;
            private Vector3 _min = Vector3.positiveInfinity, _max = Vector3.negativeInfinity;

            public int Triangles => _count / 3;

            internal int Add(float x, float y, float z, uint normal, uint tangent, Color32 colour, float u, float v)
            {
                var p = new Vector3(x, y, z);
                _min = Vector3.Min(_min, p);
                _max = Vector3.Max(_max, p);
                if (_corners == _vertices.Length) MeshBuffers.Grow(ref _vertices, _corners, _corners + 1);
                _vertices[_corners] = new Vertex { Position = p, Normal = normal, Tangent = tangent, Colour = colour, Uv = new Vector2(u, v) };
                return _corners++;
            }

            internal void Quad(int a, int b, int c, int d)
            {
                if (_count + 6 > _indices.Length) MeshBuffers.Grow(ref _indices, _count, _count + 6);
                _indices[_count++] = a;
                _indices[_count++] = b;
                _indices[_count++] = c;
                _indices[_count++] = a;
                _indices[_count++] = c;
                _indices[_count++] = d;
            }

            /// <summary>Makes the mesh and gives the arrays away: once only.</summary>
            public Mesh Upload(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertexBufferParams(_corners, Format);
                mesh.SetVertexBufferData(_vertices, 0, 0, _corners, 0, MeshUpdateFlags.DontRecalculateBounds);
                mesh.indexFormat = _corners > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetTriangles(_indices, 0, _count, 0, false);
                // Room for the lift that keeps the surface above coarser ground in the distance.
                mesh.bounds = new Bounds((_min + _max) * 0.5f + Vector3.up * 0.4f, _max - _min + new Vector3(0.1f, 0.9f, 0.1f));
                mesh.UploadMeshData(true);
                MeshBuffers.Return(ref _vertices);
                MeshBuffers.Return(ref _indices);
                return mesh;
            }
        }

        /// <summary>The meshes of one chunk by cell; empty cells are null. Positions are relative to the chunk's corner.</summary>
        internal sealed class Prepared
        {
            public readonly Buffers[] Flat = new Buffers[CellsAcross * CellsAcross], Kerbs = new Buffers[CellsAcross * CellsAcross];
        }

        public static Prepared Build(StreetPlan.Source source, WorldLayout layout)
        {
            StreetPlan plan = StreetPlan.Build(source);
            var result = new Prepared();
            float x0 = source.MinX, z0 = source.MinZ;
            foreach (List<KerbPoint> run in plan.Kerbs) Stones(result.Kerbs, run, layout, x0, z0);
            // The marks come sorted from the lowest to the topmost, with the gutters' dirt between paint and leaves.
            bool swept = false;
            foreach (StreetMark m in plan.Marks)
            {
                if (!swept && m.Art > StreetArt.Drift)
                {
                    foreach (KerbDrift d in plan.Drifts) Drift(result.Flat, plan.Kerbs[d.Run], d, layout, x0, z0);
                    swept = true;
                }
                Mark(At(result.Flat, m.X - x0, m.Z - z0), m, layout, x0, z0);
            }
            if (!swept)
                foreach (KerbDrift d in plan.Drifts) Drift(result.Flat, plan.Kerbs[d.Run], d, layout, x0, z0);
            return result;
        }

        private static Buffers At(Buffers[] cells, float x, float z)
        {
            int cx = Mathf.Clamp((int)(x / CellSize), 0, CellsAcross - 1), cz = Mathf.Clamp((int)(z / CellSize), 0, CellsAcross - 1);
            return cells[cz * CellsAcross + cx] ??= new Buffers();
        }

        private static uint Pack(float x, float y, float z, float w)
        {
            uint Part(float v) => (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f);
            return Part(x) | Part(y) << 8 | Part(z) << 16 | Part(w) << 24;
        }

        /// <summary>The upward normal of the ground at a point.</summary>
        internal static Vector3 Up(WorldLayout layout, float x, float z)
        {
            const float d = 0.7f;
            return new Vector3(layout.HeightAt(x - d, z) - layout.HeightAt(x + d, z), 2f * d, layout.HeightAt(x, z - d) - layout.HeightAt(x, z + d)).normalized;
        }

        private static byte Reach(float metres) => (byte)Mathf.Clamp(Mathf.RoundToInt(metres / 512f * 255f), 1, 255);

        // ------------------------------------------------------------------ flat marks

        private static void Mark(Buffers to, in StreetMark m, WorldLayout layout, float x0, float z0)
        {
            StreetAtlas.Tile t = StreetAtlas.Of(m.Art);
            bool paint = m.Art <= StreetArt.Band || m.Art >= StreetArt.ArrowAhead && m.Art <= StreetArt.ArrowBoth;
            bool iron = m.Art == StreetArt.Manhole || m.Art == StreetArt.Drain || m.Art == StreetArt.Cover || m.Art == StreetArt.TreePit;
            bool litter = m.Art >= StreetArt.Leaves;
            float reach = paint ? PaintReach : iron || m.Art == StreetArt.PatchA || m.Art == StreetArt.PatchB ? IronReach : GrimeReach;
            var colour = new Color32(paint ? (byte)255 : (byte)0, Reach(reach), litter ? (byte)60 : (byte)255, (byte)Mathf.RoundToInt(m.Strength * 255f));
            // Follow the ground at about its own one-metre grid.
            int along = Mathf.Max(1, Mathf.CeilToInt(m.HalfLength * 2f / 1.1f)), across = Mathf.Max(1, Mathf.CeilToInt(m.HalfWidth * 2f / 1.1f));
            float lift = paint ? 0.012f : litter ? 0.02f : 0.015f;
            float u0 = t.Repeat > 0f ? m.Shift : t.U0, u1 = t.Repeat > 0f ? m.Shift + m.HalfLength * 2f / t.Repeat : t.U1;
            float rx = m.Dz, rz = -m.Dx;
            Vector3 up = Up(layout, m.X, m.Z);
            Vector3 forward = Vector3.ProjectOnPlane(new Vector3(m.Dx, 0f, m.Dz), up).normalized;
            uint normal = Pack(up.x, up.y, up.z, 0f), tangent = Pack(forward.x, forward.y, forward.z, m.Mirrored ? -1f : 1f);
            int first = -1;
            for (int j = 0; j <= across; j++)
                for (int i = 0; i <= along; i++)
                {
                    float a = (float)i / along, b = (float)j / across, da = (a * 2f - 1f) * m.HalfLength, db = (b * 2f - 1f) * m.HalfWidth;
                    float x = m.X + m.Dx * da + rx * db, z = m.Z + m.Dz * da + rz * db;
                    int k = to.Add(x - x0, layout.HeightAt(x, z) + lift, z - z0, normal, tangent, colour, Mathf.Lerp(u0, u1, a), Mathf.Lerp(t.V0, t.V1, m.Mirrored ? 1f - b : b));
                    if (first < 0) first = k;
                }
            for (int j = 0; j < across; j++)
                for (int i = 0; i < along; i++)
                {
                    int a = first + j * (along + 1) + i, b = a + along + 1;
                    to.Quad(a, a + 1, b + 1, b);
                }
        }

        private static void Drift(Buffers[] cells, List<KerbPoint> run, KerbDrift d, WorldLayout layout, float x0, float z0)
        {
            StreetAtlas.Tile t = StreetAtlas.Of(StreetArt.Drift);
            KerbPoint from = run[d.First], to = run[d.First + d.Count - 1];
            Buffers cell = null;
            int before = -1;
            for (int i = d.First; i < d.First + d.Count; i++)
            {
                KerbPoint p = run[i];
                if (p.Height < 0f)
                {
                    before = -1;
                    continue;
                }
                Buffers here = At(cells, p.X - x0, p.Z - z0);
                // Thin out towards both ends.
                float ends = Mathf.Clamp01(Mathf.Min(p.Along - from.Along, to.Along - p.Along) / 0.8f);
                var colour = new Color32(0, Reach(GrimeReach), 200, (byte)Mathf.RoundToInt(d.Strength * ends * 255f));
                if (before >= 0 && here != cell)
                {
                    // The ribbon crosses into the next cell: close it in this one, then start again.
                    int end = Rung(cell, p, colour);
                    cell.Quad(before, end, end + 1, before + 1);
                    before = -1;
                }
                cell = here;
                int rung = Rung(cell, p, colour);
                if (before >= 0) cell.Quad(before, rung, rung + 1, before + 1);
                before = rung;
            }

            int Rung(Buffers into, in KerbPoint p, Color32 colour)
            {
                float u = d.Shift + p.Along / t.Repeat, x = p.X - p.Nx * d.Width, z = p.Z - p.Nz * d.Width;
                Vector3 up = Up(layout, p.X, p.Z);
                uint normal = Pack(up.x, up.y, up.z, 0f), tangent = Pack(-p.Nz, 0f, p.Nx, 1f);
                int a = into.Add(x - x0, layout.HeightAt(x, z) + 0.022f, z - z0, normal, tangent, colour, u, t.V0);
                into.Add(p.X - x0, layout.HeightAt(p.X, p.Z) + 0.024f, p.Z - z0, normal, tangent, colour, u, t.V1);
                return a;
            }
        }

        // ------------------------------------------------------------------ kerb stones

        // The section of the kerb from the channel to the paving: metres from the edge of the road, height of a
        // standing kerb, height of a dropped one, place on the texture, and the normal's outward and upward parts.
        private static readonly float[,] Section =
        {
            { -0.36f, 0.012f, 0.012f, 0f, 0f, 1f },
            { 0f, 0.008f, 0.008f, StreetAtlas.KerbFace, 0f, 1f },
            { 0f, 0.008f, 0.008f, StreetAtlas.KerbFace, -0.98f, 0.2f },
            { 0.012f, 0.082f, 0.02f, StreetAtlas.KerbTop - 0.012f, -0.9f, 0.43f },
            { 0.034f, 0.096f, 0.022f, StreetAtlas.KerbTop + 0.012f, -0.12f, 0.99f },
            { 0.18f, 0.098f, 0.022f, StreetAtlas.KerbBack, 0.08f, 0.99f },
            { 0.62f, 0.012f, 0.012f, 1f, 0.14f, 0.99f }
        };

        private static void Stones(Buffers[] cells, List<KerbPoint> run, WorldLayout layout, float x0, float z0)
        {
            StreetAtlas.Tile t = StreetAtlas.Kerb;
            Buffers cell = null;
            int before = -1;
            for (int i = 0; i < run.Count; i++)
            {
                KerbPoint p = run[i];
                if (p.Height < 0f)
                {
                    before = -1;
                    continue;
                }
                Buffers here = At(cells, p.X - x0, p.Z - z0);
                if (before >= 0 && here != cell)
                {
                    Join(cell, before, Ring(cell, p));
                    before = -1;
                }
                cell = here;
                int ring = Ring(cell, p);
                if (before >= 0) Join(cell, before, ring);
                before = ring;
            }

            int Ring(Buffers into, in KerbPoint p)
            {
                int first = -1;
                uint tangent = Pack(-p.Nz, 0f, p.Nx, 1f);
                for (int k = 0; k < Section.GetLength(0); k++)
                {
                    float x = p.X + p.Nx * Section[k, 0], z = p.Z + p.Nz * Section[k, 0], h = Mathf.Lerp(Section[k, 2], Section[k, 1], p.Height);
                    float tilt = Section[k, 4] * p.Height, rise = Mathf.Sqrt(Mathf.Max(0.02f, 1f - tilt * tilt));
                    // Rain stands in the channel, runs off the stones.
                    var colour = new Color32(0, 255, k < 2 ? (byte)255 : (byte)50, 255);
                    int v = into.Add(x - x0, layout.HeightAt(x, z) + h, z - z0, Pack(p.Nx * tilt, rise, p.Nz * tilt, 0f), tangent, colour, p.Along / t.Repeat, Mathf.Lerp(t.V0, t.V1, Section[k, 3]));
                    if (first < 0) first = v;
                }
                return first;
            }

            void Join(Buffers into, int a, int b)
            {
                for (int k = 0; k + 1 < Section.GetLength(0); k++)
                    if (k != 1) into.Quad(a + k, b + k, b + k + 1, a + k + 1);
            }
        }
    }
}
