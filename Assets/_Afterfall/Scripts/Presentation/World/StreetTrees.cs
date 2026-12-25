using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The trees along the streets and in the squares of a chunked world. They are not objects: each frame the ones
    /// in view are sorted by distance into three levels of detail and drawn as instances of a few shared meshes, so
    /// a whole avenue costs a handful of draws. Decoration only: no colliders, nothing saved.
    /// </summary>
    [DefaultExecutionOrder(200)] // after the camera has moved
    public sealed class StreetTrees : MonoBehaviour
    {
        public const float NearReach = 34f, MiddleReach = 112f, Reach = 820f;
        private const int Levels = 3, Batch = 256;
        private const float Wind = 0.24f;

        private struct Tree
        {
            public Vector3 World;
            public Matrix4x4 Pose; // turn and size, standing at its world position
            public float Height;
            public int Variant;
        }

        private sealed class Batches
        {
            public readonly Matrix4x4[] Poses = new Matrix4x4[Batch];
            public int Count;
            public Mesh Bark, Leaves;
        }

        private GameController _gc;
        private WorldLayout _layout;
        private readonly Batches[] _batches = new Batches[MeshFactory.AvenueVariants * Levels];
        private readonly Dictionary<long, Tree[]> _chunks = new Dictionary<long, Tree[]>();
        private readonly List<Tree[]> _near = new List<Tree[]>();
        private readonly List<long> _drop = new List<long>();
        private readonly Plane[] _planes = new Plane[6];
        private Material _bark, _leaves;
        private Texture2D _sprays;
        private Task<byte[][]> _painting;
        private float _scan;

        /// <summary>Trees drawn in the last frame, by level of detail (diagnostics, the tour).</summary>
        public readonly int[] Drawn = new int[Levels];

        public void Initialize(GameController gc, WorldLayout layout)
        {
            _gc = gc;
            _layout = layout;
            _bark = MaterialLibrary.Surface(Art.Surface.Bark, new Color(0.34f, 0.3f, 0.25f), wind: Wind);
            _painting = gc.PrepareScenery(LeafAtlas.Generate);
            for (int i = 0; i < _batches.Length; i++)
            {
                Mesh[] parts = MeshFactory.AvenueTree(i / Levels, i % Levels);
                _batches[i] = new Batches { Bark = parts[0], Leaves = parts[1] };
            }
        }

        private void LateUpdate()
        {
            if (_gc == null || !_gc.Running || _gc.CameraRig == null || _gc.CameraRig.Camera == null || !Painted()) return;
            Camera view = _gc.CameraRig.Camera;
            Vector3 eye = view.transform.position;
            _scan -= Time.unscaledDeltaTime;
            if (_scan <= 0f)
            {
                _scan = 0.5f;
                Scan(eye.ToWorld());
            }
            if (_near.Count == 0) return;

            for (int i = 0; i < Levels; i++) Drawn[i] = 0;
            GeometryUtility.CalculateFrustumPlanes(view, _planes);
            Vector3 origin = Conversions.Origin;
            // A long lens brings distant trees close.
            float zoom = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) / 0.577f;
            // Trees behind the eye still throw their shadow into the picture.
            Light sun = RenderSettings.sun;
            Vector3 shade = sun != null && sun.isActiveAndEnabled ? sun.transform.forward : Vector3.down;
            shade *= Mathf.Min(45f, 7f / Mathf.Max(0.05f, -shade.y));
            foreach (Tree[] trees in _near)
                for (int i = 0; i < trees.Length; i++)
                {
                    ref Tree t = ref trees[i];
                    Vector3 at = t.World - origin;
                    float dx = at.x - eye.x, dy = at.y - eye.y, dz = at.z - eye.z, squared = dx * dx + dy * dy + dz * dz;
                    if (squared > Reach * Reach) continue;
                    float away = Mathf.Sqrt(squared) * zoom;
                    int level = away < NearReach ? 0 : away < MiddleReach ? 1 : 2;
                    Vector3 middle = at + new Vector3(0f, t.Height * 0.5f, 0f);
                    float radius = t.Height * 0.62f;
                    if (!Seen(middle, radius) && (level == 2 || !Seen(middle + shade * 0.5f, radius) && !Seen(middle + shade, radius))) continue;
                    Batches b = _batches[t.Variant * Levels + level];
                    Matrix4x4 pose = t.Pose;
                    pose.m03 = at.x;
                    pose.m13 = at.y;
                    pose.m23 = at.z;
                    b.Poses[b.Count++] = pose;
                    Drawn[level]++;
                    if (b.Count == Batch) Draw(b, level, eye);
                }
            for (int i = 0; i < _batches.Length; i++)
                if (_batches[i].Count > 0) Draw(_batches[i], i % Levels, eye);
        }

        // The leaves are painted on a worker thread while the world loads.
        private bool Painted()
        {
            if (_painting == null) return _leaves != null;
            if (!_painting.IsCompleted) return false;
            var asset = Resources.Load<Material>("Materials/AfterfallFoliage");
            if (_painting.IsFaulted || asset == null)
            {
                Debug.LogError("[Afterfall] The street trees have no leaves: " + (_painting.Exception?.InnerException?.ToString() ?? "no material"));
                _painting = null;
                return false;
            }
            byte[][] levels = _painting.Result;
            _painting = null;
            _sprays = new Texture2D(LeafAtlas.Size, LeafAtlas.Size, TextureFormat.RGBA32, levels.Length, true)
            {
                name = "Leaf sprays", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2
            };
            for (int i = 0; i < levels.Length; i++) _sprays.SetPixelData(levels[i], i);
            _sprays.Apply(false, true);
            _leaves = new Material(asset) { name = "Street tree leaves", enableInstancing = true };
            _leaves.SetTexture("_BaseMap", _sprays);
            _leaves.SetFloat("_WindStrength", Wind);
            _leaves.SetFloat("_Cutoff", LeafAtlas.Cutoff);
            return true;
        }

        private bool Seen(Vector3 p, float radius)
        {
            for (int i = 0; i < 5; i++) // the far plane lies beyond the reach
            {
                Vector3 n = _planes[i].normal;
                if (n.x * p.x + n.y * p.y + n.z * p.z + _planes[i].distance < -radius) return false;
            }
            return true;
        }

        private void Draw(Batches b, int level, Vector3 eye)
        {
            var rp = new RenderParams(_bark)
            {
                layer = Layers.Prop, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off,
                shadowCastingMode = level == 2 ? ShadowCastingMode.Off : ShadowCastingMode.On,
                worldBounds = new Bounds(eye, Vector3.one * (level == 2 ? Reach * 2f : 300f))
            };
            Graphics.RenderMeshInstanced(rp, b.Bark, 0, b.Poses, b.Count);
            rp.material = _leaves;
            Graphics.RenderMeshInstanced(rp, b.Leaves, 0, b.Poses, b.Count);
            b.Count = 0;
        }

        private void Scan(Vector3 f)
        {
            const float size = WorldLayout.ChunkSize;
            int last = _layout.ChunksAcross - 1;
            int x0 = Mathf.Max(0, WorldLayout.ChunkOf(f.x - Reach)), x1 = Mathf.Min(last, WorldLayout.ChunkOf(f.x + Reach));
            int z0 = Mathf.Max(0, WorldLayout.ChunkOf(f.z - Reach)), z1 = Mathf.Min(last, WorldLayout.ChunkOf(f.z + Reach));
            _near.Clear();
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    long key = ChunkContent.ChunkKey(x, z);
                    if (!_chunks.TryGetValue(key, out Tree[] trees))
                    {
                        ChunkContent c = _layout.GetChunk(x, z);
                        if (c == null) continue;
                        _chunks[key] = trees = Collect(c);
                    }
                    if (trees.Length > 0) _near.Add(trees);
                }
            _drop.Clear();
            foreach (long key in _chunks.Keys)
            {
                ChunkContent.FromKey(key, out int x, out int z);
                if (Mathf.Abs((x + 0.5f) * size - f.x) > Reach + size * 2f || Mathf.Abs((z + 0.5f) * size - f.z) > Reach + size * 2f) _drop.Add(key);
            }
            foreach (long key in _drop) _chunks.Remove(key);
        }

        private static readonly Tree[] None = new Tree[0];
        private static readonly List<Tree> Found = new List<Tree>();

        private static Tree[] Collect(ChunkContent c)
        {
            Found.Clear();
            foreach ((Vec3 p, float yaw, ChunkContent.Kerb detail) in c.StreetSides)
            {
                if (detail != ChunkContent.Kerb.Tree) continue;
                int seed = Mathf.RoundToInt(p.X * 29f) * 31 + Mathf.RoundToInt(p.Z * 11f);
                float size = 0.8f + 0.36f * Noise.Hash01(8111, seed, 1), turn = yaw + 360f * Noise.Hash01(8111, seed, 2);
                var world = new Vector3(p.X, p.Y, p.Z);
                Found.Add(new Tree
                {
                    World = world, Height = 9f * size, Variant = Mathf.Min(MeshFactory.AvenueVariants - 1, (int)(Noise.Hash01(8111, seed, 3) * MeshFactory.AvenueVariants)),
                    Pose = Matrix4x4.TRS(world, Quaternion.Euler(0f, turn, 0f), new Vector3(size, size * (0.92f + 0.16f * Noise.Hash01(8111, seed, 4)), size))
                });
            }
            return Found.Count == 0 ? None : Found.ToArray();
        }

        private void OnDestroy()
        {
            // The meshes and the bark are shared; the leaves are ours.
            if (_leaves != null) Destroy(_leaves);
            if (_sprays != null) Destroy(_sprays);
        }
    }
}
