using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The street surface around the camera in a chunked world: kerb stones, worn road paint, repairs, iron covers,
    /// stains and litter. Every chunk with streets is planned and meshed on a worker thread (<see cref="StreetPlan"/>,
    /// <see cref="StreetMesher"/>) into one flat mesh and one kerb mesh per 128 m cell, all from one texture sheet.
    /// Decoration only: no colliders, nothing saved.
    /// </summary>
    public sealed class StreetViews : MonoBehaviour
    {
        public const float Radius = StreetMesher.PaintReach, Drop = 620f, KerbReach = 190f;
        private const int Cells = StreetMesher.CellsAcross;

        private sealed class View
        {
            public GameObject Root;
            public Task<StreetMesher.Prepared> Pending;
            public StreetMesher.Prepared Ready;
            public int Next;
            /// <summary>The lines its stones are laid along; null until they are planned, or without a street.</summary>
            public List<List<KerbPoint>> Runs;
            public readonly MeshRenderer[] Flat = new MeshRenderer[Cells * Cells], Kerbs = new MeshRenderer[Cells * Cells];
        }

        private GameController _gc;
        private WorldLayout _layout;
        private Transform _root;
        private Material _marks, _stones;
        private Texture2D _colour, _detail;
        private Task<StreetAtlas.Sheet> _sheet;
        private readonly Dictionary<long, View> _views = new Dictionary<long, View>();
        private readonly Dictionary<long, List<List<KerbPoint>>> _asked = new Dictionary<long, List<List<KerbPoint>>>();
        private readonly List<long> _drop = new List<long>();
        private readonly Stopwatch _watch = new Stopwatch();
        private float _scan;
        private bool _deferred;

        /// <summary>Chunks whose streets are finished, and cells drawn now (diagnostics, the tour).</summary>
        public int ReadyChunks { get; private set; }
        public int VisibleCells { get; private set; }
        /// <summary>Whether every street in sight has been built.</summary>
        public bool Settled { get; private set; }

        /// <summary>Whether the streets of every chunk within <paramref name="radius"/> of a world position are laid.</summary>
        internal bool LaidAround(Vector3 world, float radius)
        {
            float size = WorldLayout.ChunkSize;
            int last = _layout.ChunksAcross - 1;
            for (int z = Mathf.Max(0, WorldLayout.ChunkOf(world.z - radius)); z <= Mathf.Min(last, WorldLayout.ChunkOf(world.z + radius)); z++)
                for (int x = Mathf.Max(0, WorldLayout.ChunkOf(world.x - radius)); x <= Mathf.Min(last, WorldLayout.ChunkOf(world.x + radius)); x++)
                    if (Distance(world, x * size, z * size, size) < radius &&
                        (!_views.TryGetValue(ChunkContent.ChunkKey(x, z), out View v) || v.Pending != null || v.Ready != null)) return false;
            return true;
        }

        public void Initialize(GameController gc, WorldLayout layout, Transform root)
        {
            _gc = gc;
            _layout = layout;
            _root = root;
            _sheet = gc.PrepareScenery(StreetAtlas.Generate);
            HumanoidRig.Stones = StoneAt;
        }

        /// <summary>
        /// How high the stone of a kerb is over the ground at a place (Unity position), which no ray tells; 0 where there is none.
        /// </summary>
        public float StoneAt(Vector3 position)
        {
            Vector3 at = position.ToWorld();
            float behind = _layout.KerbAt(at.x, at.z);
            if (behind <= 0f || behind >= StainReach.KerbBack) return 0f;
            List<List<KerbPoint>> runs = RunsIn(WorldLayout.ChunkOf(at.x), WorldLayout.ChunkOf(at.z));
            return runs == null ? 0f : KerbShape.HeightAt(behind, StreetPlan.Standing(runs, at.x, at.z));
        }

        /// <summary>
        /// The lines the stones of a chunk are laid along. In a loaded game, or after a trip, the dead are laid down before the streets
        /// round them are planned: then they are worked out here, once, in 4 ms on average and 40 in the heart of the city.
        /// </summary>
        private List<List<KerbPoint>> RunsIn(int x, int z)
        {
            long key = ChunkContent.ChunkKey(x, z);
            if (_views.TryGetValue(key, out View v) && v.Pending == null) return v.Runs;
            if (!_asked.TryGetValue(key, out List<List<KerbPoint>> runs)) _asked[key] = runs = StreetPlan.Build(SourceOf(x, z)).Kerbs;
            return runs;
        }

        private Vector3 Focus()
        {
            if (_gc.CameraRig != null && _gc.CameraRig.Camera != null) return _gc.CameraRig.Camera.transform.position.ToWorld();
            return _gc.Player != null ? _gc.Player.transform.position.ToWorld() : Vector3.zero;
        }

        private void Update()
        {
            if (_gc == null || !_gc.Running) return;
            if (_sheet != null)
            {
                if (!_sheet.IsCompleted) return;
                Dress(_sheet);
                _sheet = null;
                return;
            }
            if (_marks == null) return;
            Finish();
            _scan -= Time.unscaledDeltaTime;
            if (_scan > 0f) return;
            _scan = 0.3f;
            Scan(Focus());
        }

        private void Dress(Task<StreetAtlas.Sheet> sheet)
        {
            var marks = Resources.Load<Material>("Materials/AfterfallStreetMarks");
            var stones = Resources.Load<Material>("Materials/AfterfallStreetKerb");
            if (sheet.IsFaulted || marks == null || stones == null)
            {
                Debug.LogError("[Afterfall] The street surface is missing: " + (sheet.Exception?.InnerException?.ToString() ?? "no material"));
                enabled = false;
                return;
            }
            _colour = Upload("Street colour", sheet.Result.Color, StreetAtlas.Width, StreetAtlas.Height, true);
            _detail = Upload("Street detail", sheet.Result.Detail, StreetAtlas.Width / 2, StreetAtlas.Height / 2, false);
            _marks = new Material(marks) { name = "Street marks" };
            _stones = new Material(stones) { name = "Kerb stones" };
            foreach (Material m in new[] { _marks, _stones })
            {
                m.SetTexture("_MainTex", _colour);
                m.SetTexture("_DetailTex", _detail);
            }
        }

        private static Texture2D Upload(string name, byte[][] levels, int width, int height, bool colour)
        {
            var t = new Texture2D(width, height, TextureFormat.RGBA32, levels.Length, !colour)
            {
                name = name, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            for (int i = 0; i < levels.Length; i++) t.SetPixelData(levels[i], i);
            t.Apply(false, true);
            return t;
        }

        // Upload a few meshes a frame inside the streaming budget.
        private void Finish()
        {
            foreach (KeyValuePair<long, View> kv in _views)
            {
                View v = kv.Value;
                if (v.Pending != null && v.Pending.IsCompleted)
                {
                    if (v.Pending.IsFaulted) Debug.LogException(v.Pending.Exception);
                    v.Ready = v.Pending.IsFaulted ? new StreetMesher.Prepared() : v.Pending.Result;
                    v.Runs = v.Ready.Runs;
                    _asked.Remove(kv.Key);
                    v.Pending = null;
                }
                if (v.Ready == null) continue;
                if (_gc.DeferScenery(ref _deferred)) return;
                _watch.Restart();
                float budget = Mathf.Max(0.4f, 1.25f - _gc.StreamingThisFrameMs);
                if (v.Root == null)
                {
                    ChunkContent.FromKey(kv.Key, out int x, out int z);
                    v.Root = new GameObject($"Streets {x},{z}");
                    v.Root.transform.SetParent(_root, false);
                    v.Root.transform.localPosition = new Vector3(x * WorldLayout.ChunkSize, 0f, z * WorldLayout.ChunkSize);
                }
                while (v.Next < Cells * Cells * 2)
                {
                    int cell = v.Next / 2;
                    bool stones = (v.Next++ & 1) == 1;
                    StreetMesher.Buffers part = stones ? v.Ready.Kerbs[cell] : v.Ready.Flat[cell];
                    if (part == null || part.Triangles == 0) continue;
                    (stones ? v.Kerbs : v.Flat)[cell] = Show(v.Root.transform, part, stones);
                    if (_watch.Elapsed.TotalMilliseconds >= budget) break;
                }
                _gc.RecordStreamingTime((float)_watch.Elapsed.TotalMilliseconds);
                if (v.Next < Cells * Cells * 2) return;
                v.Ready = null;
                StreamedMeshes.TakeOwnership(v.Root);
                ReadyChunks++;
                return;
            }
        }

        private MeshRenderer Show(Transform parent, StreetMesher.Buffers part, bool stones)
        {
            var go = new GameObject(stones ? "Kerbs" : "Surface") { layer = Layers.Terrain };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = part.Upload(go.name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = stones ? _stones : _marks;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.enabled = false; // the next scan shows it
            return r;
        }

        private void Scan(Vector3 f)
        {
            float size = WorldLayout.ChunkSize;
            int last = _layout.ChunksAcross - 1, pending = 0;
            foreach (View v in _views.Values)
                if (v.Pending != null || v.Ready != null) pending++;
            int x0 = Mathf.Max(0, WorldLayout.ChunkOf(f.x - Radius)), x1 = Mathf.Min(last, WorldLayout.ChunkOf(f.x + Radius));
            int z0 = Mathf.Max(0, WorldLayout.ChunkOf(f.z - Radius)), z1 = Mathf.Min(last, WorldLayout.ChunkOf(f.z + Radius));
            bool complete = pending == 0;
            // The nearest missing chunk whose neighbours all stand: their streets cross the border.
            long next = -1;
            float closest = Radius;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    long key = ChunkContent.ChunkKey(x, z);
                    float d = Distance(f, x * size, z * size, size);
                    if (d >= Radius || _views.ContainsKey(key)) continue;
                    complete = false;
                    if (d >= closest && next >= 0 || !_layout.IsSurrounded(x, z)) continue;
                    closest = d;
                    next = key;
                }
            if (next >= 0 && pending < (_gc.SceneryUnderLoad ? 1 : 2)) Plan(next);
            Settled = complete;

            _drop.Clear();
            int visible = 0;
            const float cell = StreetMesher.CellSize;
            foreach (KeyValuePair<long, View> kv in _views)
            {
                ChunkContent.FromKey(kv.Key, out int cx, out int cz);
                if (Distance(f, cx * size, cz * size, size) > Drop)
                {
                    _drop.Add(kv.Key);
                    continue;
                }
                View v = kv.Value;
                if (v.Root == null) continue;
                for (int i = 0; i < Cells * Cells; i++)
                {
                    float d = Distance(f, cx * size + i % Cells * cell, cz * size + i / Cells * cell, cell);
                    visible += Toggle(v.Flat[i], d < StreetMesher.PaintReach) + Toggle(v.Kerbs[i], d < KerbReach);
                }
            }
            VisibleCells = visible;
            foreach (long key in _drop)
            {
                View v = _views[key];
                if (v.Root != null) Destroy(v.Root);
                _views.Remove(key);
            }
        }

        private static int Toggle(Renderer r, bool show)
        {
            if (r == null) return 0;
            if (r.enabled != show) r.enabled = show;
            return show ? 1 : 0;
        }

        /// <summary>What the streets of a chunk are planned from.</summary>
        private StreetPlan.Source SourceOf(int x, int z)
        {
            var source = new StreetPlan.Source(x, z);
            for (int i = 0; i < _layout.FixedRoadCount; i++) source.Add(_layout.Roads[i]);
            for (int j = z - 1; j <= z + 1; j++)
                for (int i = x - 1; i <= x + 1; i++)
                {
                    ChunkContent c = i < 0 || j < 0 || i >= _layout.ChunksAcross || j >= _layout.ChunksAcross ? null : _layout.GetChunk(i, j);
                    if (c == null) continue;
                    foreach (RoadPath r in c.Streets) source.Add(r);
                    if (i != x || j != z) continue;
                    foreach ((Vec3 point, float _, ChunkContent.Kerb detail) in c.StreetSides)
                        if (detail == ChunkContent.Kerb.Tree) source.Trees.Add(point);
                }
            StreetTraffic traffic = _gc.Session.Traffic;
            if (traffic != null && traffic.Districts.Count > 0)
            {
                foreach (StreetTraffic.District d in traffic.Districts) source.Add(d);
                source.Central = true;
                source.Reserved = StreetTraffic.OnRoute;
            }
            return source;
        }

        private void Plan(long key)
        {
            ChunkContent.FromKey(key, out int x, out int z);
            StreetPlan.Source source = SourceOf(x, z);
            var view = new View();
            _views[key] = view;
            if (source.Segments.Count == 0) return; // no streets here: remembered as an empty view
            WorldLayout layout = _layout;
            view.Pending = _gc.PrepareScenery(() => StreetMesher.Build(source, layout));
        }

        private static float Distance(Vector3 p, float x, float z, float size)
        {
            float dx = Mathf.Max(0f, Mathf.Max(x - p.x, p.x - x - size)), dz = Mathf.Max(0f, Mathf.Max(z - p.z, p.z - z - size));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void OnDestroy()
        {
            if (HumanoidRig.Stones == StoneAt) HumanoidRig.Stones = null;
            // The chunks' meshes belong to their own objects (StreamedMeshes); the sheet is ours.
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { _colour, _detail, _marks, _stones })
                if (o != null) Destroy(o);
        }
    }
}
