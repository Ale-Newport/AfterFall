using System.Collections.Generic;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Street and park trees: a barked trunk with limbs under a crown of leaf sprays (<see cref="LeafAtlas"/>).</summary>
    public static partial class MeshFactory
    {
        public const int AvenueVariants = 4;

        /// <summary>
        /// One of four street trees with its pivot at the ground: [0] trunk and limbs, [1] the crown for the foliage
        /// material. Level 0 is for a few steps away, 1 for across the street, 2 for far down the avenue; the smaller
        /// levels keep some of the same sprays and make them larger, so the crown holds its shape.
        /// </summary>
        public static Mesh[] AvenueTree(int variant, int level) => NatureSet($"nat:avenue:{variant & 3}:{level}", () =>
        {
            var bark = new MeshBuilder();
            var crown = new Sprays();
            AvenueShape(variant & 3, level, bark, crown);
            return new[] { NatureBuild(bark, "street tree trunk"), crown.Build("street tree crown") };
        });

        /// <summary>Flat cards with a spray of leaves on each, in the vertex layout of the foliage shader.</summary>
        internal sealed class Sprays
        {
            public readonly List<Vector3> Positions = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Color> Colours = new List<Color>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            /// <summary>What a spray draws back into before the camera, as in <see cref="TreeMesh.Feet"/> and <see cref="TreeMesh.Ways"/>.</summary>
            public readonly List<Vector4> Feet = new List<Vector4>();
            public readonly List<Vector3> Ways = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();

            /// <summary>A spray growing from <paramref name="foot"/> along <paramref name="grow"/>, <paramref name="side"/> being half its width.</summary>
            public void Add(int spray, Vector3 foot, Vector3 grow, Vector3 side, System.Func<Vector3, Vector3> normal, System.Func<Vector3, Color> shade)
            {
                LeafAtlas.Corner(spray, out float u, out float v);
                const float rim = 0.004f;
                int first = Positions.Count;
                float length = grow.magnitude;
                for (int i = 0; i < 4; i++)
                {
                    bool right = i == 1 || i == 2, tip = i >= 2;
                    Vector3 p = foot + (right ? side : -side) + (tip ? grow : Vector3.zero);
                    Positions.Add(p);
                    Normals.Add(normal(p));
                    Colours.Add(shade(p));
                    Uvs.Add(new Vector2(u + (right ? LeafAtlas.Wide - rim : rim), v + (tip ? LeafAtlas.Tall - rim : rim)));
                    Feet.Add(new Vector4(foot.x, foot.y, foot.z, length * 0.5f));
                    Ways.Add(grow / Mathf.Max(1e-5f, length));
                }
                Triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(Positions);
                m.SetNormals(Normals);
                m.SetColors(Colours);
                m.SetUVs(0, Uvs);
                m.SetUVs(2, Feet);
                m.SetUVs(3, Ways);
                m.SetTriangles(Triangles, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }

        // Height, bottom of the crown, crown radius, how far up its widest part lies, its colour and its leaves.
        private static void AvenueForm(int v, out float height, out float low, out float radius, out float belly, out Color tone, out int leaves)
        {
            switch (v)
            {
                case 0: height = 8.8f; low = 2.6f; radius = 2.6f; belly = 0.42f; tone = new Color(0.094f, 0.135f, 0.036f); leaves = 2; break; // plane
                case 1: height = 8.2f; low = 2.4f; radius = 2.2f; belly = 0.34f; tone = new Color(0.105f, 0.15f, 0.042f); leaves = 0; break; // lime
                case 2: height = 7.4f; low = 2.5f; radius = 2.4f; belly = 0.5f; tone = new Color(0.158f, 0.118f, 0.032f); leaves = 2; break; // maple, turning
                default: height = 9f; low = 2.3f; radius = 1.75f; belly = 0.36f; tone = new Color(0.075f, 0.118f, 0.036f); leaves = 0; break; // hornbeam, narrow
            }
        }

        private static void AvenueShape(int v, int level, MeshBuilder bark, Sprays crown)
        {
            AvenueForm(v, out float height, out float low, out float radius, out float belly, out Color tone, out int leaves);
            int seed = 7300 + v * 61;
            float half = (height - low) * 0.5f;
            var heart = new Vector3(0f, low + (height - low) * (0.35f + belly * 0.3f), 0f);
            Vector3 Axis(float y) => new Vector3(Mathf.Sin(y * 0.9f + seed) * 0.05f, 0f, Mathf.Cos(y * 0.7f + seed) * 0.05f) * Mathf.Clamp01(y) + Vector3.up * y;
            // Radius of the crown at a share of its height.
            float Belly(float t)
            {
                float d = t < belly ? (belly - t) / belly : (t - belly) / (1f - belly);
                return Mathf.Sqrt(Mathf.Max(0f, 1f - d * d * (t < belly ? 0.72f : 0.94f)));
            }

            // ------------------------------------------------ trunk and limbs
            Color Skin(int i, Vector3 p, Vector3 n)
            {
                float ao = Mathf.Lerp(0.55f, 1f, Sstep(-0.1f, 0.7f, p.y)) * Mathf.Lerp(1f, 0.6f, Sstep(low, low + 1.4f, p.y));
                float moss = Mathf.Clamp01(Vector3.Dot(n, Flat(seed)) * 0.9f) * Sstep(2.2f, 0.1f, p.y);
                Color c = Color.Lerp(v == 0 ? new Color(1.3f, 1.28f, 1.14f) : Color.white, new Color(0.7f, 0.95f, 0.5f), moss * 0.6f);
                float k = 0.92f + Fbm3(p * 1.7f, seed) * 0.16f;
                return new Color(c.r * k, c.g * k, c.b * k, ao);
            }
            float top = low + (height - low) * 0.72f;
            float[] rings = level == 0 ? new[] { -0.35f, 0f, 0.18f, 0.5f, 1.4f, low, low + 1.1f, low + 2.4f, top } : level == 1 ? new[] { -0.35f, 0.2f, 1.6f, low + 0.4f, top } : new[] { -0.35f, top };
            var path = new Vector3[rings.Length];
            var girth = new float[rings.Length];
            for (int i = 0; i < rings.Length; i++)
            {
                float y = rings[i];
                path[i] = Axis(y);
                float flare = 1f + 0.55f * Mathf.Exp(-Mathf.Max(0f, y + 0.05f) * 6f);
                girth[i] = Mathf.Lerp(0.18f, 0.035f, Sstep(low * 0.6f, top + 0.4f, y)) * flare;
            }
            Tube(bark, path, girth, level == 0 ? 9 : level == 1 ? 6 : 4, Skin);

            // ------------------------------------------------ masses of leaves
            // They sit in a spiral up the crown, big and low ones first, all within its outline.
            const int count = 11;
            var masses = new Vector4[count];
            float spin = Rnd(seed, 1) * 6.283f;
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count, wide = Belly(t);
                float r = radius * 0.5f * Mathf.Lerp(1.08f, 0.82f, t) * Rnd(seed, i, 2, 0.85f, 1.15f);
                Vector3 c = Axis(Mathf.Lerp(low + r * 0.62f, height - r * 0.72f, t)) + Flat(spin + i * 2.39996f) * Mathf.Max(0f, radius * wide - r) * Rnd(seed, i, 3, 0.85f, 1.15f);
                masses[i] = new Vector4(c.x, c.y, c.z, r);
            }
            int limbs = level == 0 ? count : level == 1 ? 5 : 0;
            for (int i = 0; i < limbs; i++)
            {
                Vector3 end = masses[i], from = Axis(Mathf.Clamp(end.y - 1.25f, low * 0.86f, top - 0.2f));
                Vector3 bend = Vector3.Lerp(from, end, 0.45f) + Vector3.down * 0.16f;
                Tube(bark, new[] { from, bend, end + (end - bend) * 0.35f }, new[] { 0.075f, 0.045f, 0.012f }, level == 0 ? 5 : 3, Skin);
            }

            // Light falls from above and outside; the heart of the crown is dark.
            Color Leaf(Vector3 p, float shade)
            {
                Vector3 d = p - heart;
                float outer = Mathf.Clamp01(new Vector3(d.x / radius, d.y / half, d.z / radius).magnitude);
                float lit = Mathf.Clamp01(outer * outer * 0.62f + Mathf.Clamp01((p.y - low) / (height - low)) * 0.42f);
                float k = Mathf.Lerp(0.6f, 1.12f, lit) * shade;
                // New growth on the outside is yellower.
                return new Color(tone.r * k * Mathf.Lerp(0.92f, 1.1f, lit), tone.g * k, tone.b * k * Mathf.Lerp(1.05f, 0.88f, lit), Mathf.Lerp(0.3f, 1f, lit));
            }
            Vector3 Outward(Vector3 p) => MeshBuilder.Unit(new Vector3((p.x - heart.x) / radius, (p.y - heart.y) / half + 0.2f, (p.z - heart.z) / radius), Vector3.up);

            int step = level == 0 ? 1 : level == 1 ? 4 : 12;
            float size = level == 0 ? 0.98f : level == 1 ? 1.5f : 2.2f;
            Clothe(crown, masses, seed, 48, step, size, leaves, 0.14f, low - 0.3f, Outward, Leaf);
        }

        /// <summary>
        /// Covers masses of leaves (centre and radius) with sprays, <paramref name="each"/> to a mass, of which only every
        /// <paramref name="step"/>th is made: a step that shares no factor with the number of masses thins them all alike.
        /// </summary>
        private static void Clothe(Sprays crown, Vector4[] masses, int seed, int each, int step, float size, int leaves, float droop, float floor,
            System.Func<Vector3, Vector3> outward, System.Func<Vector3, float, Color> leaf)
        {
            int count = masses.Length;
            for (int i = 0; i < count * each; i += step)
            {
                Vector4 m = masses[i % count];
                var c = new Vector3(m.x, m.y, m.z);
                // Spread evenly over the mass, some of them inside it.
                float h = 1f - 2f * ((i / count + 0.5f) / each), flat = Mathf.Sqrt(1f - h * h), a = i * 2.39996f + Rnd(seed, i, 11) * 1.4f;
                var d = new Vector3(Mathf.Cos(a) * flat, h, Mathf.Sin(a) * flat);
                Vector3 p = c + Vector3.Scale(d, new Vector3(m.w, m.w * 0.85f, m.w)) * Rnd(seed, i, 13, 0.45f, 0.92f);
                Vector3 loose = new Vector3(Rnd(seed, i, 15) - 0.5f, Rnd(seed, i, 16) - 0.5f, Rnd(seed, i, 17) - 0.5f);
                // A spray grows outwards and hangs a little; its leaves turn their faces up and out.
                Vector3 grow = MeshBuilder.Unit(d * 0.75f + loose * 1.7f + Vector3.down * droop, d);
                Vector3 face = outward(p) * 0.8f + Vector3.up * 0.45f + new Vector3(loose.z, loose.x, loose.y) * 1.5f;
                Vector3 side = MeshBuilder.Unit(Vector3.Cross(grow, face), Vector3.right);
                Vector3 plane = MeshBuilder.Unit(Vector3.Cross(side, grow), Vector3.up);
                if (Vector3.Dot(plane, face) < 0f) plane = -plane;
                float s = size * Rnd(seed, i, 18, 0.8f, 1.2f), shade = Rnd(seed, i, 20, 0.84f, 1.18f);
                if (p.y - s * 0.3f < floor) p.y = floor + s * 0.3f;
                crown.Add(leaves + (Rnd(seed, i, 21) > 0.5f ? 1 : 0), p - grow * (s * 0.42f), grow * s, side * (s * 0.5f),
                    q => (outward(q) * 0.8f + plane * 0.45f).normalized, q => leaf(q, shade));
            }
        }

        /// <summary>Straggling plants in a planter 1.6 m long: leaves on both sides, for a one-sided material. Worker threads may call it.</summary>
        public static void PlanterPlants(MeshBuilder m, int seed, float floor)
        {
            for (int n = -1; n <= 1; n++)
            {
                Color leaf = Color.Lerp(new Color(0.07f, 0.13f, 0.035f), new Color(0.24f, 0.27f, 0.08f), Rnd(seed, n + 3));
                float tall = 0.26f + 0.34f * Rnd(seed, n + 2);
                for (int i = 0; i < 20; i++)
                {
                    float a = i * 2.4f + n, lean = 0.2f + 0.8f * Rnd(seed, i, n + 31), h = tall * Rnd(seed, i, n + 41, 0.5f, 1.15f);
                    var foot = new Vector3(n * 0.5f, floor, 0f) + Flat(a) * 0.05f;
                    Vector3 tip = foot + Flat(a) * (lean * 0.36f) + Vector3.up * h * (1.15f - lean * 0.5f), side = Flat(a + 1.5708f) * (0.025f + 0.03f * Rnd(seed, i, n + 51));
                    Vector3 middle = Vector3.Lerp(foot, tip, 0.55f) + Vector3.up * h * 0.16f;
                    Color c = leaf * Rnd(seed, i, n + 61, 0.7f, 1.25f);
                    c.a = 0.9f;
                    Color dark = c * 0.45f;
                    dark.a = 0.5f;
                    Vector3 up = (Flat(a) * 0.4f + Vector3.up).normalized;
                    int k = m.Vertex(foot, up, dark);
                    m.Vertex(middle + side, up, c);
                    m.Vertex(tip, up, c);
                    m.Vertex(middle - side, up, c);
                    m.Triangle(k, k + 1, k + 2);
                    m.Triangle(k, k + 2, k + 3);
                    m.Triangle(k, k + 2, k + 1);
                    m.Triangle(k, k + 3, k + 2);
                }
            }
        }
    }
}
