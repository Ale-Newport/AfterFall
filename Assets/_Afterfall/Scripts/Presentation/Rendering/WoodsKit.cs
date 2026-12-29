using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Meshes and materials of everything that grows in the countryside. Trees, bushes and barks are grown and painted on
    /// worker threads from launch on (<see cref="TreeForge"/>, <see cref="BarkSheet"/>, <see cref="StandInSheet"/>) and
    /// uploaded while a game loads. A model is one mesh per level of detail: its first part is wood, its second leaves.
    /// </summary>
    public static class WoodsKit
    {
        /// <summary>All models in one row: the shapes of the trees, then three of every kind of bush, log and stone.</summary>
        public const int Trees = TreeForge.Shapes, Models = Trees + TreeForge.ShrubKinds * TreeForge.ShrubVariants, Levels = TreeForge.Levels;

        /// <summary>A model at one level of detail.</summary>
        public sealed class Look
        {
            public Mesh Mesh;
            public bool Wood, Leaves;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 Position;
            public sbyte Nx, Ny, Nz, Nw;
            public ushort R, G, B, A;
            public Vector3 Uv;
            public ushort Swing, Phase;
            public ushort FootX, FootY, FootZ, Half;
            public sbyte Wx, Wy, Wz, Ww;
        }

        private static readonly VertexAttributeDescriptor[] Shape =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.SNorm8, 4)
        };

        private sealed class Grown
        {
            public string Name;
            public Vertex[] Vertices;
            public ushort[] Indices;
            public int Wood;
            public float Height, Radius;
        }

        private sealed class Painted
        {
            public BarkSheet Bark;
            public StandInSheet Far;
            public Grown[] Models, Stumps, Trunks;
            public TreeCut[] Cuts;
        }

        private static Task<Painted> _work;
        private static Look[] _looks;
        private static Mesh[] _stumps, _trunks;
        private static TreeCut[] _cuts;
        private static Texture2DArray _barks;
        private static Texture2D _pictures;
        private static Material _bark, _crown, _far;

        /// <summary>Height and reach of every model at its natural size, in metres.</summary>
        public static readonly float[] Heights = new float[Models], Reaches = new float[Models];
        /// <summary>Half the width and the height of the card that stands for each shape of tree.</summary>
        public static readonly float[] CardHalf = new float[Trees], CardHeight = new float[Trees];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (_looks == null && _work == null) _work = Start();
        }

        internal static Task FinishWarmup() => _work ?? Task.CompletedTask;

        private static Task<Painted> Start()
        {
            Task<byte[][]> leaves = LeafMaterial.Painting;
            return Task.Run(() => Work(leaves));
        }

        private static async Task<Painted> Work(Task<byte[][]> leaves)
        {
            byte[][] sprays = leaves != null ? await leaves.ConfigureAwait(false) : LeafAtlas.Generate();
            var p = new Painted { Bark = BarkSheet.Paint(), Models = new Grown[Models * Levels], Stumps = new Grown[Trees], Trunks = new Grown[Trees], Cuts = new TreeCut[Trees] };
            p.Far = StandInSheet.Draw(sprays, p.Bark);
            Parallel.For(0, p.Models.Length, i =>
            {
                int model = i / Levels, level = i % Levels;
                if (model < Trees)
                {
                    TreeForge.ShapeAt(model, out TreeKind kind, out int variant);
                    TreeModel tree = TreeForge.Grow(kind, variant, level);
                    p.Models[i] = Pack(kind + " " + variant + " level " + level, tree);
                    if (level > 0) return;
                    p.Stumps[model] = Pack(kind + " stump " + variant, TreeForge.CutStump(kind, variant));
                    p.Trunks[model] = Pack(kind + " trunk " + variant, TreeForge.CutTrunk(kind, variant, tree.Bark));
                    p.Trunks[model].Wood = 0;
                    p.Cuts[model] = TreeForge.CutOf(kind, variant, tree.Bark);
                }
                else if (level < TreeForge.ShrubLevels)
                {
                    int k = model - Trees;
                    p.Models[i] = Pack((ShrubKind)(k / TreeForge.ShrubVariants) + " " + k % TreeForge.ShrubVariants + " level " + level, TreeForge.Grow((ShrubKind)(k / TreeForge.ShrubVariants), k % TreeForge.ShrubVariants, level));
                }
            });
            return p;
        }

        private static Grown Pack(string name, TreeModel t)
        {
            var g = new Grown { Name = name, Height = t.Height, Radius = t.Radius, Wood = t.Bark.Triangles.Count };
            var vertices = new List<Vertex>(t.Bark.Points.Count + t.Crown.Points.Count);
            var indices = new List<ushort>(t.Bark.Triangles.Count + t.Crown.Triangles.Count);
            foreach (TreeMesh m in new[] { t.Bark, t.Crown })
            {
                int first = vertices.Count;
                for (int i = 0; i < m.Points.Count; i++)
                {
                    System.Numerics.Vector3 q = m.Points[i], n = m.Normals[i], uv = m.Uvs[i], way = m.Ways[i];
                    System.Numerics.Vector4 c = m.Colours[i], foot = m.Feet[i];
                    vertices.Add(new Vertex
                    {
                        Position = new Vector3(q.X, q.Y, q.Z), Nx = Signed(n.X), Ny = Signed(n.Y), Nz = Signed(n.Z),
                        R = Mathf.FloatToHalf(c.X), G = Mathf.FloatToHalf(c.Y), B = Mathf.FloatToHalf(c.Z), A = Mathf.FloatToHalf(c.W),
                        Uv = new Vector3(uv.X, uv.Y, uv.Z), Swing = Mathf.FloatToHalf(m.Sway[i].X), Phase = Mathf.FloatToHalf(m.Sway[i].Y),
                        FootX = Mathf.FloatToHalf(foot.X), FootY = Mathf.FloatToHalf(foot.Y), FootZ = Mathf.FloatToHalf(foot.Z), Half = Mathf.FloatToHalf(foot.W),
                        Wx = Signed(way.X), Wy = Signed(way.Y), Wz = Signed(way.Z)
                    });
                }
                foreach (int i in m.Triangles) indices.Add((ushort)(first + i));
            }
            g.Vertices = vertices.ToArray();
            g.Indices = indices.ToArray();
            return g;
        }

        private static sbyte Signed(float x) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(x, -1f, 1f) * 127f);

        private static void Prepare()
        {
            if (_looks != null && _looks[0].Mesh != null && _barks != null) return;
            Painted p;
            try
            {
                p = (_work ?? Start()).Result;
            }
            catch (AggregateException e)
            {
                Debug.LogWarning("[Afterfall] Growing the trees in the background failed, growing them now: " + e.InnerException?.Message);
                p = Start().Result;
            }
            _work = null;
            _looks = new Look[Models * Levels];
            for (int i = 0; i < _looks.Length; i++)
            {
                Grown g = p.Models[i];
                // Bushes have no third level: what is asked for there is its second.
                _looks[i] = g == null ? _looks[i - 1] : new Look { Mesh = Upload(g), Wood = g.Wood > 0, Leaves = g.Indices.Length > g.Wood };
                if (i % Levels != 0) continue;
                Heights[i / Levels] = g.Height;
                Reaches[i / Levels] = g.Radius;
            }
            _stumps = new Mesh[Trees];
            _trunks = new Mesh[Trees];
            _cuts = p.Cuts;
            for (int i = 0; i < Trees; i++)
            {
                _stumps[i] = Upload(p.Stumps[i]);
                _trunks[i] = Upload(p.Trunks[i], 1);
                CardHalf[i] = p.Far.HalfWidths[i];
                CardHeight[i] = p.Far.Heights[i];
            }
            _barks = new Texture2DArray(BarkSheet.Width, BarkSheet.Height, BarkSheet.Slices, TextureFormat.RGBA32, p.Bark.Levels[0].Length, true)
            {
                name = "Barks", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            for (int s = 0; s < BarkSheet.Slices; s++)
                for (int k = 0; k < p.Bark.Levels[s].Length; k++) _barks.SetPixelData(p.Bark.Levels[s][k], k, s);
            _barks.Apply(false, true);
            _pictures = new Texture2D(StandInSheet.Width, StandInSheet.Height, TextureFormat.RGBA32, p.Far.Levels.Length, true)
            {
                name = "Pictures of trees", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 1
            };
            for (int k = 0; k < p.Far.Levels.Length; k++) _pictures.SetPixelData(p.Far.Levels[k], k);
            _pictures.Apply(false, true);

            _bark = Make("AfterfallWoodsBark", "_BarkMap", _barks);
            _crown = Make("AfterfallWoodsCrown", "_BaseMap", LeafMaterial.Sheet());
            _far = Make("AfterfallWoodsFar", "_BaseMap", _pictures);
            Shader.SetGlobalVectorArray("_AfterfallBarkDeep", Row(BarkSheet.Deep, 8));
            Shader.SetGlobalVectorArray("_AfterfallBarkRidge", Row(BarkSheet.Ridge, 8));
            Shader.SetGlobalVectorArray("_AfterfallBarkSecond", Row(BarkSheet.Second, 8));
            Shader.SetGlobalFloat("_AfterfallBarkTall", BarkSheet.Tall);
            Shader.SetGlobalVectorArray("_AfterfallStandLeaf", Row(p.Far.Leaf, 32));
            Shader.SetGlobalVectorArray("_AfterfallStandWood", Row(p.Far.Wood, 32));
        }

        private static Vector4[] Row(System.Numerics.Vector3[] colours, int length)
        {
            var row = new Vector4[length];
            for (int i = 0; i < colours.Length; i++) row[i] = new Vector4(colours[i].X, colours[i].Y, colours[i].Z, 1f);
            return row;
        }

        private static Material Make(string name, string map, Texture texture)
        {
            var asset = Resources.Load<Material>("Materials/" + name);
            if (asset == null)
            {
                Debug.LogWarning($"[Afterfall] Material asset Resources/Materials/{name} missing; the forest uses the plain foliage surface.");
                return MaterialLibrary.Surface(Surface.Foliage, Color.white, doubleSided: true);
            }
            var m = new Material(asset) { name = name, enableInstancing = true };
            m.SetTexture(map, texture);
            m.SetFloat("_Cutoff", LeafAtlas.Cutoff);
            return m;
        }

        /// <summary>A mesh of leaves alone, for the shared crown material.</summary>
        internal static Mesh Upload(string name, TreeModel t)
        {
            Grown g = Pack(name, t);
            g.Wood = 0;
            return Upload(g, 1);
        }

        private static Mesh Upload(Grown g, int parts = 2)
        {
            var mesh = new Mesh { name = g.Name };
            mesh.SetVertexBufferParams(g.Vertices.Length, Shape);
            mesh.SetVertexBufferData(g.Vertices, 0, 0, g.Vertices.Length);
            mesh.SetIndexBufferParams(g.Indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(g.Indices, 0, 0, g.Indices.Length);
            // Room for the wind.
            var bounds = new Bounds(new Vector3(0f, g.Height * 0.5f, 0f), new Vector3(g.Radius * 2f + 0.6f, g.Height + 0.6f, g.Radius * 2f + 0.6f));
            const MeshUpdateFlags plain = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            mesh.subMeshCount = parts;
            if (parts > 1) mesh.SetSubMesh(0, new SubMeshDescriptor(0, g.Wood) { bounds = bounds, vertexCount = g.Vertices.Length }, plain);
            mesh.SetSubMesh(parts - 1, new SubMeshDescriptor(g.Wood, g.Indices.Length - g.Wood) { bounds = bounds, vertexCount = g.Vertices.Length }, plain);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        // ---------------------------------------------------------------- asking for it

        public static Material Bark { get { Prepare(); return _bark; } }
        public static Material Crown { get { Prepare(); return _crown; } }
        public static Material Far { get { Prepare(); return _far; } }

        public static Look Get(int model, int level)
        {
            Prepare();
            return _looks[model * Levels + level];
        }

        public static Mesh Stump(int tree)
        {
            Prepare();
            return _stumps[tree];
        }

        /// <summary>What falls of a tree besides its crown: the wood above the cut, in one part; and where it was cut.</summary>
        public static Mesh Trunk(int tree, out TreeCut cut)
        {
            Prepare();
            cut = _cuts[tree];
            return _trunks[tree];
        }

        public static int ModelOf(TreeKind kind, int variant) => TreeForge.ShapeIndex(kind, variant % TreeForge.Variants(kind));
        public static int ModelOf(ShrubKind kind, int variant) => Trees + (int)kind * TreeForge.ShrubVariants + variant % TreeForge.ShrubVariants;

        /// <summary>The kind of tree a resource node shows, by its visual ("tree_pine" and so on).</summary>
        public static bool TryTree(string visual, out TreeKind kind)
        {
            switch (visual)
            {
                case "tree_pine": kind = TreeKind.Pine; return true;
                case "tree_birch": kind = TreeKind.Birch; return true;
                case "tree_spruce": kind = TreeKind.Spruce; return true;
                case "tree_oak": kind = TreeKind.Oak; return true;
                case "tree_dead": kind = TreeKind.Dead; return true;
                default: kind = TreeKind.Pine; return false;
            }
        }

        /// <summary>Puts a model under <paramref name="parent"/> as an object of its own, with all its levels of detail.</summary>
        public static GameObject Place(Transform parent, string name, int model)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            int levels = model < Trees ? Levels : TreeForge.ShrubLevels;
            var lods = new LOD[levels];
            for (int i = 0; i < levels; i++)
            {
                Look look = Get(model, i);
                GameObject part = Shapes.Mesh(go.transform, "Level " + i, look.Mesh, _bark, Vector3.zero);
                var r = part.GetComponent<MeshRenderer>();
                r.sharedMaterials = new[] { _bark, _crown };
                r.lightProbeUsage = LightProbeUsage.Off;
                lods[i] = new LOD(i == levels - 1 ? 0f : i == 0 ? 0.3f : 0.12f, new Renderer[] { r });
            }
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.RecalculateBounds();
            return go;
        }
    }
}
