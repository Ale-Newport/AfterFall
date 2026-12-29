using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>The trees of the countryside.</summary>
    public enum TreeKind { Pine, Birch, Spruce, Oak, Dead }

    /// <summary>
    /// Grows the trees of the forest: trunk, limbs and twigs as bark, needles and leaves as folded cards cut out by
    /// <see cref="LeafAtlas"/>. Every kind has a few shapes, every shape three levels of detail made of the same boughs,
    /// so that one can fade into the next. Deterministic and free of UnityEngine: workers grow them, ArtPreview draws them.
    /// </summary>
    public static partial class TreeForge
    {
        /// <summary>Levels of detail: a few steps away, across a clearing, across a valley.</summary>
        public const int Levels = 3;
        /// <summary>Kinds of bark, one slice of the bark sheet each; the last is the stone of boulders.</summary>
        public const int SpruceBark = 0, PineBark = 1, BirchBark = 2, OakBark = 3, DeadBark = 4, StoneBark = 5;

        public static int Variants(TreeKind kind) => kind == TreeKind.Dead ? 2 : kind == TreeKind.Birch || kind == TreeKind.Oak ? 3 : 4;

        /// <summary>All shapes of all kinds in one row, as the stand-ins are ordered.</summary>
        public const int Shapes = 16;

        public static int ShapeIndex(TreeKind kind, int variant)
        {
            int first = 0;
            for (int k = 0; k < (int)kind; k++) first += Variants((TreeKind)k);
            return first + variant;
        }

        public static void ShapeAt(int index, out TreeKind kind, out int variant)
        {
            kind = TreeKind.Pine;
            while (index >= Variants(kind)) index -= Variants(kind++);
            variant = index;
        }

        public static TreeModel Grow(TreeKind kind, int variant, int level)
        {
            var t = new TreeModel();
            switch (kind)
            {
                case TreeKind.Pine: Pine(t, variant, level); break;
                case TreeKind.Birch: Birch(t, variant, level); break;
                case TreeKind.Spruce: Spruce(t, variant, level); break;
                case TreeKind.Oak: Oak(t, variant, level); break;
                default: Dead(t, variant, level); break;
            }
            if (level == Levels - 1) Join(t);
            t.Measure();
            return t;
        }

        /// <summary>Puts the wood into the crown's mesh as plain coloured faces (uv.z below zero), so a tree far away is one draw.</summary>
        private static void Join(TreeModel t)
        {
            TreeMesh b = t.Bark, c = t.Crown;
            int first = c.Points.Count;
            for (int i = 0; i < b.Points.Count; i++)
            {
                int kind = (int)MathF.Round(b.Uvs[i].Z);
                Vector3 own = Vector3.Lerp(BarkSheet.Deep[kind], BarkSheet.Ridge[kind], kind == BirchBark ? 0.85f : 0.5f);
                Vector4 k = b.Colours[i];
                c.Add(b.Points[i], b.Normals[i], new Vector4(k.X * own.X, k.Y * own.Y, k.Z * own.Z, k.W), Solid, b.Sway[i]);
            }
            foreach (int i in b.Triangles) c.Triangles.Add(first + i);
            b.Clear();
        }

        /// <summary>The place on the sheet that means: no spray, a plain face in the vertex colour.</summary>
        private static readonly Vector3 Solid = new Vector3(0f, 0f, -1f);

        // ---------------------------------------------------------------- tools

        private static readonly Vector3 Up = Vector3.UnitY;

        private static float Roll(int seed, int a, int b = 0) => TextureSynth.Hash01(seed * 31 + a, b * 57 + 11, 9001 + seed);
        private static float Roll(int seed, int a, int b, float lo, float hi) => lo + (hi - lo) * Roll(seed, a, b);
        private static float Mix(float a, float b, float t) => a + (b - a) * t;
        private static float Smooth(float a, float b, float x) => TextureSynth.SmoothStep(a, b, x);
        private static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
        private static Vector3 Flat(float angle) => new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));

        private static Vector3 Unit(Vector3 v, Vector3 otherwise)
        {
            float l = v.Length();
            return l > 1e-5f ? v / l : otherwise;
        }

        /// <summary>
        /// The sway of a bough at one of its points. By it a bough is told from the trunk (<see cref="Stem"/>), so even its foot has a
        /// little: else the foot stays on the trunk as a lump where the rest gives way to the camera.
        /// </summary>
        private static Vector2 Bough(float swing, float phase) => new Vector2(MathF.Max(0.002f, swing), phase);

        /// <summary>
        /// A round stem along <paramref name="path"/>. The bark runs around it a whole number of times and along it in
        /// metres; <paramref name="shade"/> gives the colour (linear, a multiplier of the bark's own) and openness. What sways is a
        /// bough: before the camera it draws back ring by ring into its own middle and so ends in a point. What does not stays.
        /// </summary>
        private static void Stem(TreeMesh m, IList<Vector3> path, IList<float> girth, int sides, int bark, Func<int, Vector3, Vector3, Vector4> shade, Func<int, Vector2> sway, float turns = 0f, bool closed = true, float lumps = 0f)
        {
            if (turns <= 0f) turns = MathF.Max(1f, MathF.Round(girth[0] * 6.283f / 0.85f));
            int rows = path.Count, first = m.Points.Count;
            float along = 0f;
            Vector3 right = Unit(Vector3.Cross(Unit(path[1] - path[0], Up), new Vector3(0.31f, 0.17f, 0.93f)), Vector3.UnitX);
            for (int i = 0; i < rows; i++)
            {
                Vector3 way = Unit(path[Math.Min(rows - 1, i + 1)] - path[Math.Max(0, i - 1)], Up);
                right = Unit(right - way * Vector3.Dot(right, way), Vector3.UnitX);
                Vector3 ahead = Vector3.Cross(way, right);
                Vector2 swings = sway(i);
                // The rings of a limb are a metre apart: each answers for the half of the way to the next.
                float before = i > 0 ? (path[i] - path[i - 1]).Length() : 0f, behind = i < rows - 1 ? (path[i + 1] - path[i]).Length() : 0f;
                along += before;
                for (int k = 0; k <= sides; k++)
                {
                    float a = k * 6.2831853f / sides;
                    Vector3 n = right * MathF.Cos(a) + ahead * MathF.Sin(a);
                    float r = girth[i];
                    if (lumps > 0f) r *= 1f + lumps * (0.5f * MathF.Sin(a * 3f + 1.1f) + 0.35f * MathF.Sin(a * 5f + 2.3f)) * MathF.Exp(-along * 1.5f);
                    Vector3 p = path[i] + n * r;
                    m.Add(p, n, shade(i, p, n), new Vector3(turns * k / sides, along, bark), swings, swings.X > 0f ? new Vector4(path[i], MathF.Max(before, behind) * 0.5f) : new Vector4(p, 0f), Vector3.Zero);
                }
            }
            for (int i = 0; i < rows - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = first + i * (sides + 1) + k, b = a + 1, c = a + sides + 1, d = c + 1;
                    Vector3 o = m.Normals[a] + m.Normals[b];
                    m.Face(a, c, b, o);
                    m.Face(b, c, d, o);
                }
            if (!closed) return;
            int end = first + (rows - 1) * (sides + 1);
            Vector3 tip = Unit(path[rows - 1] - path[rows - 2], Up);
            Vector3 point = path[rows - 1] + tip * girth[rows - 1] * 0.6f;
            Vector2 last = sway(rows - 1);
            int middle = m.Add(point, tip, shade(rows - 1, path[rows - 1], tip), new Vector3(turns * 0.5f, along, bark), last, last.X > 0f ? new Vector4(path[rows - 1], (path[rows - 1] - path[rows - 2]).Length() * 0.5f) : new Vector4(point, 0f), Vector3.Zero);
            for (int k = 0; k < sides; k++) m.Face(end + k, middle, end + k + 1, tip);
        }

        /// <summary>
        /// A card with a spray on it: from <paramref name="foot"/> along <paramref name="grow"/>, <paramref name="side"/>
        /// half its width. <paramref name="fold"/> lifts its midrib like the ridge of a tent, <paramref name="sag"/> lets its
        /// far end hang (both in shares of its size), in one or two pieces.
        /// </summary>
        private static void Card(TreeMesh m, int spray, Vector3 foot, Vector3 grow, Vector3 side, float fold, float sag, int pieces, Func<Vector3, Vector3, Vector3> normal, Func<Vector3, float, Vector4> shade, float swing0, float swing1, float phase, bool mirror = false)
        {
            LeafAtlas.Corner(spray, out float u, out float v);
            const float rim = 0.002f;
            Vector3 plane = Unit(Vector3.Cross(side, grow), Up);
            if (plane.Y < 0f) plane = -plane;
            float length = grow.Length(), half = side.Length();
            // Before the camera a spray draws back into its foot as a whole.
            var root = new Vector4(foot, length * 0.5f);
            Vector3 ahead = Unit(grow, Up);
            int across = fold > 0f ? 3 : 2, first = m.Points.Count;
            for (int row = 0; row <= pieces; row++)
            {
                float t = row / (float)pieces;
                for (int col = 0; col < across; col++)
                {
                    float s = col / (across - 1f) * 2f - 1f;
                    Vector3 p = foot + grow * t + side * s - Up * (sag * length * t * t) - plane * (fold * half * MathF.Abs(s) * (0.35f + 0.65f * t));
                    Vector3 face = Unit(plane + side / MathF.Max(1e-4f, half) * (s * fold * 0.8f), plane);
                    float w = mirror ? -s : s;
                    m.Add(p, normal(p, face), shade(p, t), new Vector3(u + rim + (w * 0.5f + 0.5f) * (LeafAtlas.Wide - 2f * rim), v + rim + t * (LeafAtlas.Tall - 2f * rim), t), new Vector2(Mix(swing0, swing1, t), phase), root, ahead);
                }
            }
            for (int row = 0; row < pieces; row++)
                for (int col = 0; col < across - 1; col++)
                {
                    int a = first + row * across + col, b = a + 1, c = a + across, d = c + 1;
                    m.Face(a, c, b, plane);
                    m.Face(b, c, d, plane);
                }
        }
    }
}
