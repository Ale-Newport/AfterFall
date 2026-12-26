using System;
using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What burns, which decides how its flames stand (<see cref="FlameCards"/>).</summary>
    internal enum FireShape
    {
        Campfire,
        Brazier,
        Grill,
        Hearth,
        StoveWindow,
        Furnace,
        Pyre
    }

    /// <summary>
    /// The cards a fire is drawn on (Flames.shader): where each tongue stands and how large it is, the embers, the coals.
    /// The cards of a shape are always the same ones; what tells two fires apart is a number in their property block.
    /// </summary>
    internal sealed class FlameCards
    {
        private const float IsTongue = 0f, IsEmber = 1f, IsCoals = 2f, IsBehind = 3f;

        private static readonly Mesh[] Shapes = new Mesh[7];

        public readonly List<Vector3> Feet = new List<Vector3>();
        public readonly List<Vector3> Sizes = new List<Vector3>();
        public readonly List<Vector4> Looks = new List<Vector4>();
        private readonly List<int> _corners = new List<int>();
        private Bounds _bounds;

        /// <summary>A tongue that stands on <paramref name="foot"/>. The lower its <paramref name="rank"/> (0 to 1), the longer it burns.</summary>
        public void Tongue(Vector3 foot, float halfWidth, float height, float seed, float rank) => Card(foot, halfWidth, height, seed, IsTongue, rank, height, halfWidth);

        /// <summary>An ember that flies up again and again, about <paramref name="rise"/> metres high.</summary>
        public void Ember(Vector3 from, float size, float rise, float seed, float rank) => Card(from, size, rise, seed, IsEmber, rank, rise * 1.2f, rise * 0.6f);

        /// <summary>A bed of coals lying flat.</summary>
        public void Coals(Vector3 at, float radius, float seed) => Card(at, radius, radius, seed, IsCoals, 0f, 0.02f, radius);

        /// <summary>Flames seen through an opening that faces +Z: a stove's glass, a furnace's mouth.</summary>
        public void Behind(Vector3 foot, float halfWidth, float height, float seed) => Card(foot, halfWidth, height, seed, IsBehind, 0f, height, halfWidth);

        private void Card(Vector3 at, float half, float height, float seed, float kind, float rank, float up, float side)
        {
            int v = Feet.Count;
            for (int k = 0; k < 4; k++)
            {
                Feet.Add(at);
                Sizes.Add(new Vector3(half, height, seed));
                float x = k == 1 || k == 2 ? 1f : -1f, y = k >= 2 ? 1f : 0f;
                // Embers and coals spread about their middle, the others stand on their foot.
                if (kind == IsEmber || kind == IsCoals) y = y * 2f - 1f;
                Looks.Add(new Vector4(x, y, kind, rank));
            }
            _corners.Add(v);
            _corners.Add(v + 2);
            _corners.Add(v + 1);
            _corners.Add(v);
            _corners.Add(v + 3);
            _corners.Add(v + 2);
            // Room for a flare and for the wind.
            var box = new Bounds(at + Vector3.up * (up * 0.75f), new Vector3(side * 2f + up, up * 1.6f, side * 2f + up));
            if (v == 0) _bounds = box;
            else _bounds.Encapsulate(box);
        }

        /// <summary>Tongues and embers over an oval of ground, the highest in its middle.</summary>
        public FlameCards Heap(Vector3 middle, float halfX, float halfZ, int tongues, Vector2 heights, Vector2 halfWidths, int embers, float rise, int salt)
        {
            for (int i = 0; i < tongues; i++)
            {
                float a = i * 2.399963f + salt, r = Mathf.Sqrt((i + 0.4f) / tongues), high = 1f - r * 0.5f;
                Vector3 foot = middle + new Vector3(Mathf.Cos(a) * r * halfX, Fixed(i, salt) * 0.04f, Mathf.Sin(a) * r * halfZ);
                // The first are the highest; between the big ones stand small ones.
                float height = Mathf.Lerp(heights.x, heights.y, (i % 3 == 2 ? 0.25f : 0.55f) * Fixed(i, salt + 1) + (i % 3 == 0 ? 0.45f : 0.2f)) * high;
                Tongue(foot, Mathf.Lerp(halfWidths.x, halfWidths.y, Fixed(i, salt + 2)), height, Fixed(i, salt + 3) * 7f + i * 0.37f, i / (float)tongues);
            }
            for (int i = 0; i < embers; i++)
            {
                float a = Fixed(i, salt + 5) * 6.2832f, r = 0.7f * Mathf.Sqrt(Fixed(i, salt + 6));
                Ember(middle + new Vector3(Mathf.Cos(a) * r * halfX, heights.x * 0.5f, Mathf.Sin(a) * r * halfZ), 0.0045f + 0.004f * Fixed(i, salt + 7), rise, Fixed(i, salt + 8) * 5f + i, i / (float)embers);
            }
            return this;
        }

        /// <summary>
        /// Spilt fuel burning on the ground out to <paramref name="radius"/> metres about the origin: the outermost flames come
        /// last and go first. <paramref name="standOn"/> gives the height of the ground at a spot (x, z), or NaN where no fuel got to.
        /// In the open they close to one blaze a good deal higher than a man's waist; <paramref name="high"/> and
        /// <paramref name="wide"/> keep them under a ceiling and between walls.
        /// </summary>
        public FlameCards Ground(float radius, int salt, float high, float wide, Func<float, float, float> standOn)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(radius * radius * 7f), 18, 78);
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.399963f + salt, r = Mathf.Sqrt((i + 0.5f) / count), x = Mathf.Cos(a) * r * radius * 0.9f, z = Mathf.Sin(a) * r * radius * 0.9f;
                float y = standOn(x, z);
                if (float.IsNaN(y)) continue;
                bool big = i % 3 == 0;
                float height = high * (big ? Mathf.Lerp(1.1f, 2.1f, Fixed(i, salt)) : Mathf.Lerp(0.5f, 1f, Fixed(i, salt)));
                Tongue(new Vector3(x, y - 0.03f, z), wide * (big ? Mathf.Lerp(0.7f, 1.1f, Fixed(i, salt + 1)) : Mathf.Lerp(0.5f, 0.8f, Fixed(i, salt + 1))), height * (1.1f - 0.5f * r * r),
                    Fixed(i, salt + 2) * 9f + i * 0.31f, r * 0.8f + 0.2f * Fixed(i, salt + 3));
                if (i % 5 == 0) Ember(new Vector3(x, y + 0.2f, z), 0.007f, 2.6f, i * 1.7f, i / (float)count);
            }
            // Between and before them a low sheet of flame that runs over the whole of it.
            count = Mathf.Clamp(Mathf.RoundToInt(radius * radius * 5f), 14, 54);
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.399963f + salt + 1.1f, r = Mathf.Sqrt((i + 0.5f) / count), x = Mathf.Cos(a) * r * radius * 0.97f, z = Mathf.Sin(a) * r * radius * 0.97f;
                float y = standOn(x, z);
                if (float.IsNaN(y)) continue;
                Tongue(new Vector3(x, y - 0.03f, z), wide * Mathf.Lerp(0.8f, 1.3f, Fixed(i, salt + 5)), high * Mathf.Lerp(0.3f, 0.55f, Fixed(i, salt + 6)), Fixed(i, salt + 7) * 9f + i * 0.43f, r * 0.85f);
            }
            return this;
        }

        public void Clear()
        {
            Feet.Clear();
            Sizes.Clear();
            Looks.Clear();
            _corners.Clear();
        }

        public Mesh ToMesh(string name, bool keep)
        {
            var mesh = new Mesh { name = name };
            WriteTo(mesh);
            mesh.UploadMeshData(!keep);
            return mesh;
        }

        public void WriteTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(Feet);
            mesh.SetNormals(Sizes);
            mesh.SetUVs(0, Looks);
            mesh.SetTriangles(_corners, 0, false);
            mesh.bounds = _bounds;
        }

        /// <summary>The mesh of a shape about its own origin; made once and shared. Sizes are those of the models it burns in.</summary>
        public static Mesh For(FireShape shape)
        {
            if (Shapes[(int)shape] == null) Shapes[(int)shape] = Of(shape).ToMesh("Flames " + shape, false);
            return Shapes[(int)shape];
        }

        internal static FlameCards Of(FireShape shape)
        {
            var c = new FlameCards();
            switch (shape)
            {
                case FireShape.Campfire:
                    c.Coals(new Vector3(0f, 0.03f, 0f), 0.42f, 1.3f);
                    return c.Heap(new Vector3(0f, 0.05f, 0f), 0.27f, 0.27f, 13, new Vector2(0.28f, 1.02f), new Vector2(0.12f, 0.22f), 10, 1.9f, 3);
                case FireShape.Brazier:
                    c.Coals(new Vector3(0f, 0.01f, 0f), 0.24f, 2.1f);
                    return c.Heap(new Vector3(0f, 0.01f, 0f), 0.17f, 0.17f, 10, new Vector2(0.2f, 0.72f), new Vector2(0.09f, 0.16f), 8, 1.6f, 11);
                case FireShape.Grill:
                    c.Coals(new Vector3(0f, 0.01f, 0f), 0.25f, 3.7f);
                    return c.Heap(new Vector3(0f, 0.01f, 0f), 0.19f, 0.15f, 7, new Vector2(0.06f, 0.2f), new Vector2(0.05f, 0.09f), 2, 0.8f, 23);
                case FireShape.Hearth:
                    c.Coals(new Vector3(0f, 0.02f, 0.02f), 0.33f, 4.9f);
                    return c.Heap(new Vector3(0f, 0.07f, 0f), 0.27f, 0.1f, 12, new Vector2(0.18f, 0.62f), new Vector2(0.09f, 0.16f), 5, 0.6f, 31);
                case FireShape.StoveWindow:
                    c.Behind(Vector3.zero, 0.17f, 0.18f, 5.3f);
                    return c;
                case FireShape.Furnace:
                    c.Behind(new Vector3(0f, 0.02f, -0.12f), 0.24f, 0.34f, 6.1f);
                    return c.Heap(new Vector3(0f, 0.05f, 0f), 0.17f, 0.08f, 8, new Vector2(0.1f, 0.34f), new Vector2(0.06f, 0.11f), 3, 0.4f, 41);
                default:
                    // A body, from its heels at the origin to its head at +Z.
                    return c.Heap(new Vector3(0f, 0.06f, 0.86f), 0.24f, 0.86f, 20, new Vector2(0.4f, 1.25f), new Vector2(0.2f, 0.36f), 12, 2.2f, 53);
            }
        }

        private static float Fixed(int i, int salt)
        {
            unchecked
            {
                uint h = (uint)(i * 374761393 + salt * 668265263);
                h = (h ^ h >> 13) * 1274126177u;
                return ((h ^ h >> 16) & 0xffff) / 65536f;
            }
        }
    }
}
