using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Material class of a part of an item model. Unity maps each to a shared surface material (wood grain,
    /// brushed metal, fabric weave, ...); the icon renderer gives each its own sheen.
    /// </summary>
    public enum ItemSurface
    {
        /// <summary>Smooth plastic or painted finish.</summary>
        Plain,
        /// <summary>Unvarnished, matte: paper, card, cardboard, food skins.</summary>
        Matte,
        Wood,
        Metal,
        Painted,
        Rust,
        Fabric,
        Knit,
        Leather,
        Rubber,
        Glass,
        Stone,
        /// <summary>A liquid seen through glass or in an open vessel.</summary>
        Liquid,
        /// <summary>The smooth white coat of fridges, ranges and washing machines, without the chips of painted steel.</summary>
        Enamel
    }

    /// <summary>A point or direction in an item model, in metres (Y up).</summary>
    public struct P3
    {
        public float X, Y, Z;

        public P3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static readonly P3 Zero = new P3(0f, 0f, 0f);
        public static readonly P3 Up = new P3(0f, 1f, 0f);
        public static readonly P3 Right = new P3(1f, 0f, 0f);
        public static readonly P3 Forward = new P3(0f, 0f, 1f);

        public static P3 operator +(P3 a, P3 b) => new P3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static P3 operator -(P3 a, P3 b) => new P3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static P3 operator -(P3 a) => new P3(-a.X, -a.Y, -a.Z);
        public static P3 operator *(P3 a, float k) => new P3(a.X * k, a.Y * k, a.Z * k);
        public static P3 operator *(float k, P3 a) => new P3(a.X * k, a.Y * k, a.Z * k);

        public static float Dot(P3 a, P3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static P3 Cross(P3 a, P3 b) => new P3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static P3 Lerp(P3 a, P3 b, float t) => a + (b - a) * t;

        public float Length => MathF.Sqrt(X * X + Y * Y + Z * Z);

        public P3 Normalized(P3 fallback)
        {
            float l = Length;
            return l > 1e-9f ? this * (1f / l) : fallback;
        }

        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
    }

    /// <summary>An affine transform: a 3×3 matrix (rows) and a translation. Compose with <c>a * b</c> (b first).</summary>
    public struct Xf
    {
        public float M00, M01, M02, M10, M11, M12, M20, M21, M22;
        public P3 T;

        public static readonly Xf Identity = new Xf { M00 = 1f, M11 = 1f, M22 = 1f };

        public static Xf Move(float x, float y, float z) => new Xf { M00 = 1f, M11 = 1f, M22 = 1f, T = new P3(x, y, z) };
        public static Xf Move(P3 p) => Move(p.X, p.Y, p.Z);
        public static Xf Scale(float x, float y, float z) => new Xf { M00 = x, M11 = y, M22 = z };
        public static Xf Scale(float k) => Scale(k, k, k);

        public static Xf RotX(float deg)
        {
            float r = deg * MathF.PI / 180f, c = MathF.Cos(r), s = MathF.Sin(r);
            return new Xf { M00 = 1f, M11 = c, M12 = -s, M21 = s, M22 = c };
        }

        public static Xf RotY(float deg)
        {
            float r = deg * MathF.PI / 180f, c = MathF.Cos(r), s = MathF.Sin(r);
            return new Xf { M00 = c, M02 = s, M11 = 1f, M20 = -s, M22 = c };
        }

        public static Xf RotZ(float deg)
        {
            float r = deg * MathF.PI / 180f, c = MathF.Cos(r), s = MathF.Sin(r);
            return new Xf { M00 = c, M01 = -s, M10 = s, M11 = c, M22 = 1f };
        }

        /// <summary>Euler rotation applied Z, then X, then Y (Unity's order), in degrees.</summary>
        public static Xf Rot(float x, float y, float z) => RotY(y) * RotX(x) * RotZ(z);

        public static Xf operator *(Xf a, Xf b)
        {
            var r = new Xf
            {
                M00 = a.M00 * b.M00 + a.M01 * b.M10 + a.M02 * b.M20,
                M01 = a.M00 * b.M01 + a.M01 * b.M11 + a.M02 * b.M21,
                M02 = a.M00 * b.M02 + a.M01 * b.M12 + a.M02 * b.M22,
                M10 = a.M10 * b.M00 + a.M11 * b.M10 + a.M12 * b.M20,
                M11 = a.M10 * b.M01 + a.M11 * b.M11 + a.M12 * b.M21,
                M12 = a.M10 * b.M02 + a.M11 * b.M12 + a.M12 * b.M22,
                M20 = a.M20 * b.M00 + a.M21 * b.M10 + a.M22 * b.M20,
                M21 = a.M20 * b.M01 + a.M21 * b.M11 + a.M22 * b.M21,
                M22 = a.M20 * b.M02 + a.M21 * b.M12 + a.M22 * b.M22
            };
            r.T = a.Point(b.T);
            return r;
        }

        public P3 Point(P3 p) => new P3(M00 * p.X + M01 * p.Y + M02 * p.Z + T.X, M10 * p.X + M11 * p.Y + M12 * p.Z + T.Y, M20 * p.X + M21 * p.Y + M22 * p.Z + T.Z);
        public P3 Dir(P3 d) => new P3(M00 * d.X + M01 * d.Y + M02 * d.Z, M10 * d.X + M11 * d.Y + M12 * d.Z, M20 * d.X + M21 * d.Y + M22 * d.Z);

        /// <summary>Transforms a normal (inverse transpose, by cofactors), renormalised.</summary>
        public P3 Normal(P3 n)
        {
            float c00 = M11 * M22 - M12 * M21, c01 = M12 * M20 - M10 * M22, c02 = M10 * M21 - M11 * M20;
            float c10 = M02 * M21 - M01 * M22, c11 = M00 * M22 - M02 * M20, c12 = M01 * M20 - M00 * M21;
            float c20 = M01 * M12 - M02 * M11, c21 = M02 * M10 - M00 * M12, c22 = M00 * M11 - M01 * M10;
            // (M⁻¹)ᵀ = cofactors / det: the sign of the determinant keeps mirrored normals pointing out.
            var r = new P3(c00 * n.X + c01 * n.Y + c02 * n.Z, c10 * n.X + c11 * n.Y + c12 * n.Z, c20 * n.X + c21 * n.Y + c22 * n.Z);
            return (Mirrors ? -r : r).Normalized(n);
        }

        /// <summary>True when the transform mirrors (triangles must flip to keep facing out).</summary>
        public bool Mirrors => M00 * (M11 * M22 - M12 * M21) - M01 * (M10 * M22 - M12 * M20) + M02 * (M10 * M21 - M11 * M20) < 0f;
    }

    /// <summary>
    /// A triangle mesh of an item model, independent of Unity: positions, normals and sRGB colours per vertex,
    /// triangles grouped by <see cref="ItemSurface"/>. The Unity adapter turns each group into a submesh with
    /// that surface's material (colours converted to linear there); the icon renderer rasterises it directly.
    /// </summary>
    public sealed class ItemMesh
    {
        public readonly List<P3> Positions = new List<P3>();
        public readonly List<P3> Normals = new List<P3>();
        public readonly List<Rgba> Colors = new List<Rgba>();
        public readonly Dictionary<ItemSurface, List<int>> Triangles = new Dictionary<ItemSurface, List<int>>();

        /// <summary>Surface of the triangles added next.</summary>
        public ItemSurface Surface = ItemSurface.Plain;

        /// <summary>Where the thing lets out what it holds (the end of an extinguisher's hose), when that matters.</summary>
        public P3? Spout;

        /// <summary>The flame a thing gives when it is struck or lit, or null: where it stands, which way it is blown (nowhere: it rises), and how high it is (m).</summary>
        public (P3 At, P3 Blown, float High)? Flame;

        public int VertexCount => Positions.Count;

        public int TriangleCount
        {
            get
            {
                int n = 0;
                foreach (List<int> t in Triangles.Values) n += t.Count / 3;
                return n;
            }
        }

        public int Vertex(P3 p, P3 n, Rgba c)
        {
            Positions.Add(p);
            Normals.Add(n);
            Colors.Add(c);
            return Positions.Count - 1;
        }

        /// <summary>
        /// Adds a triangle, wound so its face points the way its vertex normals do (Unity culls back faces), so
        /// builders need not track winding and mirrored parts stay correct.
        /// </summary>
        public void Tri(int a, int b, int c)
        {
            if (!Triangles.TryGetValue(Surface, out List<int> list)) Triangles[Surface] = list = new List<int>();
            P3 face = P3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
            P3 n = Normals[a] + Normals[b] + Normals[c];
            list.Add(a);
            if (P3.Dot(face, n) < 0f)
            {
                list.Add(c);
                list.Add(b);
            }
            else
            {
                list.Add(b);
                list.Add(c);
            }
        }

        public void Quad(int a, int b, int c, int d)
        {
            Tri(a, b, c);
            Tri(a, c, d);
        }

        /// <summary>Copies another mesh in, transformed (its surfaces kept).</summary>
        public void Append(ItemMesh other, Xf xf)
        {
            int start = Positions.Count;
            for (int i = 0; i < other.Positions.Count; i++)
            {
                Positions.Add(xf.Point(other.Positions[i]));
                Normals.Add(xf.Normal(other.Normals[i]));
                Colors.Add(other.Colors[i]);
            }
            bool flip = xf.Mirrors;
            foreach (KeyValuePair<ItemSurface, List<int>> g in other.Triangles)
            {
                if (!Triangles.TryGetValue(g.Key, out List<int> list)) Triangles[g.Key] = list = new List<int>();
                for (int i = 0; i < g.Value.Count; i += 3)
                {
                    list.Add(start + g.Value[i]);
                    list.Add(start + g.Value[flip ? i + 2 : i + 1]);
                    list.Add(start + g.Value[flip ? i + 1 : i + 2]);
                }
            }
        }

        public void Transform(Xf xf)
        {
            if (Spout is P3 o) Spout = xf.Point(o);
            if (Flame is { } f) Flame = (xf.Point(f.At), xf.Point(f.Blown) - xf.Point(P3.Zero), f.High);
            for (int i = 0; i < Positions.Count; i++)
            {
                Positions[i] = xf.Point(Positions[i]);
                Normals[i] = xf.Normal(Normals[i]);
            }
            if (!xf.Mirrors) return;
            foreach (List<int> list in Triangles.Values)
                for (int i = 0; i < list.Count; i += 3)
                {
                    int t = list[i + 1];
                    list[i + 1] = list[i + 2];
                    list[i + 2] = t;
                }
        }

        public void Bounds(out P3 min, out P3 max)
        {
            min = new P3(float.MaxValue, float.MaxValue, float.MaxValue);
            max = new P3(float.MinValue, float.MinValue, float.MinValue);
            foreach (P3 p in Positions)
            {
                min = new P3(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y), Math.Min(min.Z, p.Z));
                max = new P3(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y), Math.Max(max.Z, p.Z));
            }
            if (Positions.Count == 0) min = max = P3.Zero;
        }

        /// <summary>
        /// How large the pattern of worn paint is on this thing, against its size on a machine in the world: small on a tool. On a
        /// cabinet the same few chips would then come round every half metre like wallpaper, so there it has its full size.
        /// </summary>
        public float PaintScale
        {
            get
            {
                if (!Triangles.TryGetValue(ItemSurface.Painted, out List<int> painted) || painted.Count == 0) return 0.3f;
                P3 min = Positions[painted[0]], max = min;
                foreach (int i in painted)
                {
                    P3 p = Positions[i];
                    min = new P3(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y), Math.Min(min.Z, p.Z));
                    max = new P3(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y), Math.Max(max.Z, p.Z));
                }
                P3 size = max - min;
                float broad = size.X + size.Y + size.Z - Math.Max(size.X, Math.Max(size.Y, size.Z)) - Math.Min(size.X, Math.Min(size.Y, size.Z));
                return broad > 0.4f ? 1.2f : 0.3f;
            }
        }

        /// <summary>True when every value is finite and every index in range (the validator's check).</summary>
        public bool IsWellFormed(out string problem)
        {
            problem = null;
            for (int i = 0; i < Positions.Count; i++)
            {
                P3 p = Positions[i], n = Normals[i];
                if (!Finite(p.X) || !Finite(p.Y) || !Finite(p.Z) || !Finite(n.X) || !Finite(n.Y) || !Finite(n.Z))
                {
                    problem = $"vertex {i} is not finite";
                    return false;
                }
            }
            foreach (List<int> list in Triangles.Values)
                foreach (int idx in list)
                    if (idx < 0 || idx >= Positions.Count)
                    {
                        problem = $"index {idx} out of range";
                        return false;
                    }
            if (TriangleCount == 0) problem = "no triangles";
            return problem == null;
        }

        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
