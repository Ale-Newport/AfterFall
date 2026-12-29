using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Views of a chunked world (version 3) around the camera: each chunk's props (bridges, rail,
    /// enterable buildings, village houses) within <see cref="PropRadius"/>; Kesselmouth's merged
    /// buildings with colliders within <see cref="CityDetailRadius"/>; its skyline of boxes out to
    /// <see cref="SkylineRadius"/>; and a coarse far-terrain mesh (12 km, coloured by biome) under the
    /// detailed terrain tiles so the land and the city reach the horizon. Geometry is prepared on worker
    /// threads and turned into GameObjects a mesh at a time; what it replaces stays until all of it is there.
    /// </summary>
    public sealed class ChunkViews : MonoBehaviour
    {
        public const float PropRadius = 900f, PropDrop = 1150f;
        public const float CityDetailRadius = 760f, CityDetailDrop = 980f;
        public const float SkylineRadius = 2600f, SkylineDrop = 3000f;
        private const float FarSize = 12000f, FarStep = 96f, FarRecenter = 1500f;

        private sealed class View
        {
            public GameObject Props, Detail, Skyline;
            public CityMesher.Obstacles Obstacles;
            public CityMesher.Drawn Drawn;
            public Task<CityMesher.Prepared> Pending;
            public bool PendingDetail;

            /// <summary>What was known of its windows when the detailed mesh was made, and for the one being made.</summary>
            public StreetWindows Windows, PendingWindows;

            /// <summary>The burnt-out cars its streets are drawn with.</summary>
            public List<DecorPiece> Burnt;

            /// <summary>The detailed mesh must be made again (windows in it have changed, or the fall got further).</summary>
            public bool Dirty;

            /// <summary>
            /// The time whose traces of the fall its streets show, and whether the next mesh brings them up to date. A
            /// building coming or going leaves them as they are: nothing may turn up around the player.
            /// </summary>
            public double TracedAt;
            public bool Retrace;

            /// <summary>Counts detailed meshes put in place (the city buildings wait for theirs before going).</summary>
            public int Version, RemainingProps;
        }

        /// <summary>Lists the buildings standing for real in a chunk, by their places in <see cref="ChunkContent.Blocks"/> (not shown in its merged mesh).</summary>
        public System.Action<long, List<int>> Standing;

        /// <summary>What the fall had left in a chunk's streets by a time (asked from the workers); null without an outbreak.</summary>
        public System.Func<ChunkContent, double, List<DecorPiece>> Traces;

        /// <summary>
        /// Asks for a chunk's detailed mesh to be made again. What the fall left there only changes with <paramref name="traces"/>.
        /// </summary>
        public void Rebuild(long chunkKey, bool traces = false)
        {
            if (!_views.TryGetValue(chunkKey, out View v)) return;
            v.Dirty = true;
            v.Retrace |= traces;
        }

        /// <summary>
        /// A building of a chunk now stands for real, or gives way to its stand-in again: the merged mesh and the colliders follow
        /// at once. One that is not drawn yet asks when it is (<see cref="Standing"/>).
        /// </summary>
        internal void Stand(long chunkKey, int block, bool real)
        {
            if (!_views.TryGetValue(chunkKey, out View v) || v.Detail == null) return;
            v.Drawn.Show(block, !real);
            v.Obstacles.Show(block, !real);
        }

        /// <summary>Whether a building can give way to its stand-in as that is drawn now (<see cref="StreetWindows.StillRight"/>).</summary>
        internal bool StandInReady(long chunkKey, string plan, bool traces)
        {
            if (!_views.TryGetValue(chunkKey, out View v) || v.Detail == null || v.Dirty) return false;
            // Neither may the mesh on its way show it otherwise.
            if (Coming(chunkKey, v) && !v.PendingWindows.StillRight(_gc.Session.World, plan, traces)) return false;
            return v.Windows.StillRight(_gc.Session.World, plan, traces);
        }

        /// <summary>The time as of which a chunk's streets show what the fall left in them; now for one that is not drawn yet.</summary>
        internal double TracedAt(long chunkKey) => _views.TryGetValue(chunkKey, out View v) && !v.Retrace && (v.Detail != null || (Coming(chunkKey, v) && v.PendingDetail)) ? v.TracedAt : _gc.Session.Now;

        /// <summary>Whether a chunk's streets are drawn in detail, or about to be.</summary>
        public bool Detailed(long chunkKey) => _views.TryGetValue(chunkKey, out View v) && (v.Detail != null || (Coming(chunkKey, v) && v.PendingDetail));

        private bool Coming(long key, View v) => v.Pending != null || Raised(key);

        /// <summary>How many detailed meshes a chunk has had (0 when it has none).</summary>
        public int DetailVersion(long chunkKey) => _views.TryGetValue(chunkKey, out View v) && v.Detail != null ? v.Version : -1;

        /// <summary>Adds the burnt-out cars within a radius of a point in the streets that are drawn.</summary>
        internal void BurntNear(Vec3 at, float radius, List<DecorPiece> into)
        {
            for (int z = WorldLayout.ChunkOf(at.Z - radius); z <= WorldLayout.ChunkOf(at.Z + radius); z++)
                for (int x = WorldLayout.ChunkOf(at.X - radius); x <= WorldLayout.ChunkOf(at.X + radius); x++)
                {
                    if (!_views.TryGetValue(ChunkContent.ChunkKey(x, z), out View v) || v.Burnt == null) continue;
                    foreach (DecorPiece p in v.Burnt)
                        if (Vec3.DistanceXZ(p.At, at) < radius) into.Add(p);
                }
        }

        /// <summary>Whether everything within <paramref name="radius"/> of a world position stands in full detail, props too.</summary>
        internal bool CompleteAround(Vector3 world, float radius)
        {
            bool all = true;
            ForChunks(world, radius, (x, z, d) =>
            {
                ChunkContent c = _layout.GetChunk(x, z);
                if (c == null || !_views.TryGetValue(c.Key, out View v) || c.Props.Count > 0 && (v.Props == null || v.RemainingProps > 0) || c.Blocks.Count > 0 && v.Detail == null) all = false;
            });
            return all;
        }

        private GameController _gc;
        private WorldLayout _layout;
        private BasinWorld _basin;
        private Transform _root;
        private readonly Dictionary<long, View> _views = new Dictionary<long, View>();
        private readonly List<(long Key, GameObject Owner, PropPlacement Prop)> _propQueue = new List<(long, GameObject, PropPlacement)>();
        // A teleport can make several dozen descriptors eligible at once. Queue keys, never
        // retain whole chunks here. Count both workers and completed meshes awaiting upload.
        private const int MaxCityJobs = 3;
        private int _cityJobs;
        // The main thread hands each job an exclusive workspace. At most three of
        // each kind can exist, including those still in flight. Nothing is static.
        private readonly Stack<CityMesher.Kit> _cityBuffers = new Stack<CityMesher.Kit>(MaxCityJobs);
        private readonly Stack<MeshBuilder> _skyBuffers = new Stack<MeshBuilder>(MaxCityJobs);
        // The chunk that is being turned into objects.
        private CityMesher.Raising _raising;
        private CityMesher.Prepared _raisingFrom;
        private long _raisingKey;
        private readonly List<int> _standing = new List<int>();
        internal int DetailedReuses { get; private set; }
        internal int SkylineReuses { get; private set; }
        private int _nextSkylineFrame;
        private readonly List<long> _drop = new List<long>();
        private readonly List<(float Distance, long Key)> _cityQueue = new List<(float, long)>();
        private Vector3 _propFocus;
        private float _scan;
        private bool _deferred;
        private GameObject _far;
        private Mesh _farMesh;
        private Material _horizon;
        private Texture2D _loadedTiles;
        private byte[] _loadedTilePixels;
        private int _tileRevision = -1;
        private Vector3 _farCenter = new Vector3(float.NaN, 0, 0);
        private Task<(Vector3[] V, Color[] C, int[] T)> _farTask;
        private Vector3 _farTaskCenter;

        public int DetailedChunks { get; private set; }
        public int SkylineChunks { get; private set; }
        public int PropChunks { get; private set; }

        public void Initialize(GameController gc, WorldLayout layout, Transform root)
        {
            _gc = gc;
            _layout = layout;
            _basin = layout.Chunks as BasinWorld;
            _root = root;
            Traces = gc.StreetTraces();
            CityMesher.Prepare();
        }

        private Vector3 Focus()
        {
            if (_gc.CameraRig != null && _gc.CameraRig.Camera != null) return _gc.CameraRig.Camera.transform.position.ToWorld();
            return _gc.Player != null ? _gc.Player.transform.position.ToWorld() : Vector3.zero;
        }

        /// <summary>Whether the props and the street of the chunk at a place stand (waking up far away waits for them).</summary>
        public bool StandsAt(Afterfall.Core.Vec3 place)
        {
            ChunkContent c = _layout.GetChunk(WorldLayout.ChunkOf(place.X), WorldLayout.ChunkOf(place.Z));
            if (c == null || !_views.TryGetValue(c.Key, out View v)) return false;
            return (c.Props.Count == 0 || (v.Props != null && v.RemainingProps == 0)) && (c.Blocks.Count == 0 || v.Detail != null);
        }

        private View Get(long key)
        {
            if (!_views.TryGetValue(key, out View v)) _views[key] = v = new View();
            return v;
        }

        [SerializeField, Range(0.5f, 6f)] private float integrationBudgetMs = 1.8f;

        private void Update()
        {
            if (_gc == null || _layout == null) return;
            Vector3 f = Focus();
            _gc.Session.Streaming.ViewFocus = new Vec3(f.x, f.y, f.z);
            foreach (View v in _views.Values) v.Drawn?.CatchUp();
            UpdateFar(f);
            _scan -= Time.unscaledDeltaTime;
            if (_gc.DeferScenery(ref _deferred)) return;
            double started = Time.realtimeSinceStartupAsDouble;

            // Ground and navigation can have spent part of this frame already. Keep
            // the deadline in double precision even after a long session.
            float budget = _gc.SceneryUnderLoad ? integrationBudgetMs * .5f : integrationBudgetMs;
            double propDeadline = started + Mathf.Max(.2f, budget - _gc.StreamingThisFrameMs) * .001;
            // Finish at most one prepared city chunk, then a few props, per frame.
            RaiseCity(f, propDeadline);
            // A chunk's buildings are obstacles (and floors) for the NavMesh once they all stand.
            for (int i = 0; i < 6 && _propQueue.Count > 0; i++)
            {
                if (Time.realtimeSinceStartupAsDouble >= propDeadline) break;
                int last = _propQueue.Count - 1;
                (long key, GameObject owner, PropPlacement p) = _propQueue[last];
                _propQueue.RemoveAt(last);
                if (!_views.TryGetValue(key, out View v) || v.Props == null || v.Props != owner) continue;
                if (--v.RemainingProps == 0) Arrived(key);
                GameObject go = PropBuilder.Build(p);
                if (go == null) continue;
                BridgeEnds.Join(go, p, _layout);
                go.transform.SetParent(v.Props.transform, false); // world coordinates as local ones under the anchor
                Shapes.SetLayerRecursive(go, Layers.Prop);
            }

            // Avoid stacking a neighbourhood scan onto an expensive mesh upload.
            // Cap the extra wait even during continuous arrivals.
            if (_scan <= 0f && (_scan <= -.05f || Time.realtimeSinceStartupAsDouble < propDeadline))
            {
                _scan = 0.4f;
                Scan(f);
            }
            StartCityJobs(f);
            _gc.RecordStreamingTime((float)((Time.realtimeSinceStartupAsDouble - started) * 1000));
        }

        /// <summary>A chunk this near should have been drawn long ago (somebody arrived from far away): it is finished in one frame.</summary>
        private const float Overdue = 300f;

        // Turns the prepared chunk into objects until the time is up, and shows it once it is whole.
        private void RaiseCity(Vector3 f, double deadline)
        {
            if (_raising == null && !BeginCity(f)) return;
            View v = _views[_raisingKey];
            ChunkContent.FromKey(_raisingKey, out int x, out int z);
            bool whole = v.Detail == null && Distance(f, x, z) < Overdue;
            while (!_raising.Whole && _raising.Step())
                if (!whole && Time.realtimeSinceStartupAsDouble >= deadline) return;
            // The buildings that stand for real can be taken out in the frame it is shown in.
            if (!whole && v.PendingDetail && !_raising.Drawn.Settled) return;
            CityMesher.Raising made = _raising;
            CityMesher.Prepared from = _raisingFrom;
            _raising = null;
            _raisingFrom = null;
            if (!Wanted(v, f, x, z)) made.Abandon();
            else if (v.PendingDetail) ShowDetail(v, made, from);
            else
            {
                v.Skyline = made.Root;
                v.Skyline.SetActive(true);
            }
            // Obstacles copy their seats from the kit. Return only after that copy.
            Recycle(from);
        }

        private bool BeginCity(Vector3 f)
        {
            foreach (var kv in _views)
            {
                View v = kv.Value;
                if (v.Pending == null || !v.Pending.IsCompleted) continue;
                CityMesher.Prepared prep = v.Pending.Result;
                v.Pending = null;
                _cityJobs--;
                ChunkContent.FromKey(kv.Key, out int x, out int z);
                if (!Wanted(v, f, x, z))
                {
                    Recycle(prep);
                    continue;
                }
                _raisingKey = kv.Key;
                _raisingFrom = prep;
                _raising = new CityMesher.Raising(prep, _root);
                return true;
            }
            return false;
        }

        // Whether a prepared chunk is still to be shown. It is not when what is in it changed meanwhile: a departing building
        // must never take the old mesh for its new one.
        private bool Wanted(View v, Vector3 f, int x, int z)
        {
            float d = Distance(f, x, z);
            if (d > (v.PendingDetail ? CityDetailDrop : SkylineDrop)) return false;
            if (!v.PendingDetail) return v.Detail == null && v.Skyline == null;
            if (!v.Dirty || v.Detail == null) return true;
            _cityQueue.Add((d, ChunkContent.ChunkKey(x, z)));
            return false;
        }

        private void ShowDetail(View v, CityMesher.Raising made, CityMesher.Prepared from)
        {
            // A rebuild replaces the old mesh only now that the new one is ready (no gap).
            if (v.Detail != null)
            {
                // Destroying waits for the end of the frame: until then its lamps would count twice.
                v.Detail.SetActive(false);
                Destroy(v.Detail);
                v.Drawn.Release();
            }
            v.Detail = made.Root;
            v.Drawn = made.Drawn;
            v.Windows = v.PendingWindows;
            v.Burnt = from.Burnt;
            if (v.Obstacles == null)
            {
                v.Obstacles = new CityMesher.Obstacles(from, _root);
                Arrived(_raisingKey);
            }
            _standing.Clear();
            Standing?.Invoke(_raisingKey, _standing);
            foreach (var spec in from.Colliders) v.Obstacles.Show(spec.Block, !_standing.Contains(spec.Block));
            foreach (int block in _standing) v.Drawn.Show(block, false);
            v.Detail.SetActive(true);
            v.Version++;
            if (v.Skyline != null) Destroy(v.Skyline);
            v.Skyline = null;
        }

        // A superseded or out-of-range mesh still owns a completed worker's buffers.
        private void Recycle(CityMesher.Prepared prep)
        {
            if (prep.Kit != null)
            {
                prep.Kit.Recycle();
                _cityBuffers.Push(prep.Kit);
            }
            else
            {
                prep.Sky.Recycle();
                prep.SkyGlow.Recycle();
                _skyBuffers.Push(prep.Sky);
            }
        }

        // Whether a chunk's mesh is on its way from a worker's hands to the street.
        private bool Raised(long key) => _raising != null && _raisingKey == key;

        private void StartCityJobs(Vector3 focus)
        {
            // Keep active jobs. Limit new work while recovering from a long frame.
            int limit = _gc.SceneryUnderLoad ? 1 : MaxCityJobs;
            while (_cityJobs < limit && _cityQueue.Count != 0)
            {
                int last = _cityQueue.Count - 1;
                long key = _cityQueue[last].Key;
                _cityQueue.RemoveAt(last);
                if (!_views.TryGetValue(key, out View v) || v.Pending != null || Raised(key)) continue;
                ChunkContent.FromKey(key, out int x, out int z);
                float d = Distance(focus, x, z);
                if (d >= SkylineRadius) continue;
                ChunkContent c = _layout.GetChunk(x, z);
                if (c == null) continue;
                if (d < CityDetailRadius)
                {
                    if (v.Detail != null && !v.Dirty) continue;
                    v.PendingDetail = true;
                    v.Dirty = false;
                    if (v.Detail == null || v.Retrace) v.TracedAt = _gc.Session.Now;
                    v.Retrace = false;
                    double at = v.TracedAt;
                    if (_cityBuffers.Count > 0) DetailedReuses++;
                    var kit = _cityBuffers.Count > 0 ? _cityBuffers.Pop() : new CityMesher.Kit();
                    var traces = Traces;
                    WorldLayout layout = _layout;
                    StreetWindows windows = v.PendingWindows = StreetWindows.In(_gc.Session.World, c);
                    v.Pending = _gc.PrepareScenery(() =>
                    {
                        CityMesher.Prepared prep = CityMesher.PrepareDetailed(c, kit);
                        CityMesher.ChangedWindows(kit, c, windows, prep.Origin);
                        if (traces != null)
                        {
                            List<DecorPiece> left = traces(c, at);
                            CityMesher.Aftermath(kit, layout, c, left, windows, prep.Origin);
                            prep.Burnt = left.FindAll(p => p.Kind == DecorKind.Wreck);
                        }
                        kit.Pack();
                        return prep;
                    });
                }
                else
                {
                    if (v.Detail != null || v.Skyline != null) continue;
                    v.PendingDetail = false;
                    if (_skyBuffers.Count > 0) SkylineReuses++;
                    var sky = _skyBuffers.Count > 0 ? _skyBuffers.Pop() : new MeshBuilder();
                    v.Pending = _gc.PrepareScenery(() => CityMesher.PrepareSkyline(c, sky));
                }
                _cityJobs++;
            }
        }

        private void Scan(Vector3 f)
        {
            float size = WorldLayout.ChunkSize;
            _layout.IntegrateReady(6);

            _cityQueue.Clear();
            int detailed = 0, sky = 0, props = 0;
            bool addedProps = false;
            ForChunks(f, SkylineDrop, (x, z, d) =>
            {
                ChunkContent c = _layout.GetChunk(x, z);
                if (c == null) return;
                View v = Get(c.Key);
                if (d < PropRadius && v.Props == null && c.Props.Count > 0)
                {
                    v.Props = new GameObject($"Props {x},{z}");
                    v.Props.transform.SetParent(_root, false);
                    v.RemainingProps = c.Props.Count;
                    foreach (PropPlacement p in c.Props) _propQueue.Add((c.Key, v.Props, p));
                    addedProps = true;
                }
                if (c.Blocks.Count == 0 || v.Pending != null || Raised(c.Key) || d >= SkylineRadius) return;
                if (d < CityDetailRadius ? v.Detail == null || v.Dirty : v.Detail == null && v.Skyline == null)
                    _cityQueue.Add((d, c.Key));
            });
            _cityQueue.Sort((a, b) => b.Distance.CompareTo(a.Distance));

            // Use spare capacity to extend the skyline. A large jump can leave hundreds of
            // optional descriptors competing with terrain and colliders at the new location.
            // Keep full resolution and sight distance, but spend a frame budget on prefetch.
            bool needDetail = _cityQueue.Count > 0 && _cityQueue[_cityQueue.Count - 1].Distance < CityDetailRadius;
            if (_basin != null && !_gc.Teleporting && !needDetail && _layout.PendingChunks < 2 &&
                Time.frameCount >= _nextSkylineFrame && _cityJobs < MaxCityJobs)
            {
                bool busy = _propQueue.Count > 0 || _gc.NavBaking ||
                    (_gc.TerrainTiles != null && _gc.TerrainTiles.PaintingTiles > 0);
                _nextSkylineFrame = Time.frameCount + (busy ? 30 : 12);
                float first = float.PositiveInfinity, second = float.PositiveInfinity;
                int ax = -1, az = -1, bx = -1, bz = -1;
                ForChunks(f, SkylineRadius, (x, z, d) =>
                {
                    if (d >= second || _layout.HasChunk(x, z) || _layout.IsChunkPending(x, z)) return;
                    if (_basin.IsCoast ? !_basin.HasCoastBuildings(x, z) : _basin.CityDensity((x + .5f) * size, (z + .5f) * size) <= .08f) return;
                    if (d < first)
                    {
                        (second, bx, bz) = (first, ax, az);
                        (first, ax, az) = (d, x, z);
                    }
                    else (second, bx, bz) = (d, x, z);
                });
                if (ax >= 0) _layout.RequestChunk(ax, az);
                if (!busy && bx >= 0 && _layout.PendingChunks < 2) _layout.RequestChunk(bx, bz);
            }

            if (_propQueue.Count > 0 && (addedProps || (f - _propFocus).sqrMagnitude > 64f * 64f))
            {
                _propFocus = f;
                float Distance(PropPlacement p)
                {
                    float dx = p.Position.X - f.x, dz = p.Position.Z - f.z;
                    return dx * dx + dz * dz;
                }
                // Pop the nearest prop first so the walls at an arrival point precede distant scenery.
                _propQueue.Sort((a, b) => Distance(b.Prop).CompareTo(Distance(a.Prop)));
            }

            var drop = _drop;
            drop.Clear();
            foreach (var kv in _views)
            {
                ChunkContent.FromKey(kv.Key, out int x, out int z);
                float d = Distance(f, x, z);
                View v = kv.Value;
                if (v.Props != null && d > PropDrop)
                {
                    Destroy(v.Props);
                    v.Props = null;
                }
                if (v.Detail != null && d > CityDetailDrop)
                {
                    Destroy(v.Detail);
                    v.Detail = null;
                    v.Burnt = null;
                    v.Drawn.Release();
                    v.Drawn = null;
                    v.Obstacles.Release();
                    v.Obstacles = null;
                }
                if (v.Skyline != null && (d > SkylineDrop || v.Detail != null))
                {
                    Destroy(v.Skyline);
                    v.Skyline = null;
                }
                // Leaving detail range: the skyline takes over (next scan prepares it).
                if (v.Props == null && v.Detail == null && v.Skyline == null && v.Pending == null && !Raised(kv.Key) && d > SkylineDrop) drop.Add(kv.Key);
                if (v.Detail != null) detailed++;
                if (v.Skyline != null) sky++;
                if (v.Props != null) props++;
            }
            foreach (long k in drop) _views.Remove(k);
            DetailedChunks = detailed;
            SkylineChunks = sky;
            PropChunks = props;
        }

        // The walls and roofs of a chunk stand: people walk round them, and near the camera rain runs off them and puddles mirror them.
        private void Arrived(long key)
        {
            ChunkContent.FromKey(key, out int x, out int z);
            float size = WorldLayout.ChunkSize;
            _gc.MarkNavDirty(new Rect(x * size, z * size, size, size));
            if (_gc.Wet != null && Distance(Focus(), x, z) < RoofMap.Size * 0.5f) _gc.Wet.Recast();
        }

        private static float Distance(Vector3 p, int x, int z)
        {
            float size = WorldLayout.ChunkSize;
            float dx = Mathf.Max(0f, Mathf.Max(x * size - p.x, p.x - (x + 1) * size));
            float dz = Mathf.Max(0f, Mathf.Max(z * size - p.z, p.z - (z + 1) * size));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void ForChunks(Vector3 p, float radius, System.Action<int, int, float> each)
        {
            int n = _layout.ChunksAcross;
            int x0 = Mathf.Max(0, WorldLayout.ChunkOf(p.x - radius)), x1 = Mathf.Min(n - 1, WorldLayout.ChunkOf(p.x + radius));
            int z0 = Mathf.Max(0, WorldLayout.ChunkOf(p.z - radius)), z1 = Mathf.Min(n - 1, WorldLayout.ChunkOf(p.z + radius));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Distance(p, x, z);
                    if (d <= radius) each(x, z, d);
                }
        }

        // ------------------------------------------------------------------ far terrain

        private void UpdateFar(Vector3 f)
        {
            if (_farTask != null && _farTask.IsCompleted)
            {
                (Vector3[] v, Color[] c, int[] t) = _farTask.Result;
                _farTask = null;
                if (_far != null) Destroy(_farMesh);
                else
                {
                    _far = new GameObject("Far terrain");
                    _far.transform.SetParent(_root, false);
                    _far.AddComponent<MeshFilter>();
                    var r = _far.AddComponent<MeshRenderer>();
                    int side = WorldBuilder.TilesAcross(_layout);
                    _loadedTiles = new Texture2D(side, side, TextureFormat.R8, false, true)
                    {
                        name = "Resident terrain sectors",
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp
                    };
                    _loadedTilePixels = new byte[side * side];
                    _horizon = new Material(Resources.Load<Shader>("BasinHorizon"));
                    _horizon.SetFloat("_InverseWorldSize", 1f / _layout.Size);
                    _horizon.SetTexture("_LoadedTiles", _loadedTiles);
                    r.sharedMaterial = _horizon;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                var mesh = new Mesh { name = "Far terrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.vertices = v;
                mesh.colors = c;
                mesh.triangles = t;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                _farMesh = mesh;
                _far.GetComponent<MeshFilter>().sharedMesh = mesh;
                _farCenter = _farTaskCenter;
            }
            var tiles = _gc.TerrainTiles;
            if (_loadedTiles != null && tiles != null && _tileRevision != tiles.TileRevision)
            {
                tiles.CopyLoadedTiles(_loadedTilePixels);
                _loadedTiles.SetPixelData(_loadedTilePixels, 0);
                _loadedTiles.Apply(false, false);
                _tileRevision = tiles.TileRevision;
            }
            if (_farTask != null) return;
            if (!float.IsNaN(_farCenter.x) && Mathf.Abs(f.x - _farCenter.x) < FarRecenter && Mathf.Abs(f.z - _farCenter.z) < FarRecenter) return;
            Vector3 centre = new Vector3(Mathf.Round(f.x / FarStep) * FarStep, 0f, Mathf.Round(f.z / FarStep) * FarStep);
            _farTaskCenter = centre;
            WorldLayout layout = _layout;
            BasinWorld basin = _basin;
            _farTask = _gc.PrepareScenery(() => BuildFar(layout, basin, centre));
        }

        private void OnDestroy()
        {
            _raising?.Abandon();
            if (_farMesh != null) Destroy(_farMesh);
            if (_horizon != null) Destroy(_horizon);
            if (_loadedTiles != null) Destroy(_loadedTiles);
        }

        /// <summary>The far-terrain grid: map heights lowered under the detailed tiles, vertex colours by biome.</summary>
        private static (Vector3[], Color[], int[]) BuildFar(WorldLayout layout, BasinWorld basin, Vector3 centre)
        {
            int n = Mathf.RoundToInt(FarSize / FarStep);
            int verts = n + 1;
            var v = new Vector3[verts * verts];
            var c = new Color[verts * verts];
            // The mean colours of the same layers the detailed ground is painted with (WorldBuilder), so that a tile which
            // comes or goes does not change the colour of the land. Woods are mostly crowns from afar.
            Color dry = GroundSurfaces.Tone(TerrainSurfaces.DryGrass), rock = GroundSurfaces.Tone(TerrainSurfaces.Rock), snow = GroundSurfaces.Tone(TerrainSurfaces.Snow), sand = GroundSurfaces.Tone(TerrainSurfaces.Sand);
            Color open = Color.Lerp(GroundSurfaces.Tone(TerrainSurfaces.Meadow), dry, 0.4f), town = Color.Lerp(GroundSurfaces.Tone(GroundSurfaces.Paving), dry, 0.65f);
            Color wood = Color.Lerp(GroundSurfaces.Tone(TerrainSurfaces.ForestFloor), new Color(0.034f, 0.054f, 0.018f), 0.6f);
            float x0 = centre.x - FarSize * 0.5f, z0 = centre.z - FarSize * 0.5f;
            for (int j = 0; j < verts; j++)
                for (int i = 0; i < verts; i++)
                {
                    float x = Mathf.Clamp(x0 + i * FarStep, 0f, layout.Size), z = Mathf.Clamp(z0 + j * FarStep, 0f, layout.Size);
                    float h = layout.MapHeightAt(x, z);
                    v[j * verts + i] = new Vector3(x, layout.FarHeightAt(x, z), z);
                    Color col = open;
                    if (basin != null)
                    {
                        BiomeSample b = basin.Biome(x, z);
                        col = Color.Lerp(col, wood, Mathf.Clamp01(b.Forest));
                        col = Color.Lerp(col, dry, b.Farm * 0.6f + b.Moor * 0.7f);
                        col = Color.Lerp(col, sand, b.Badlands * 0.8f);
                        col = Color.Lerp(col, town, b.City * 0.85f);
                        col = Color.Lerp(col, rock, b.Mountain * Mathf.Clamp01((h - 300f) / 200f) * 0.7f);
                        col = Color.Lerp(col, snow, b.Snow);
                        col = Color.Lerp(col, sand, b.Beach);
                    }
                    c[j * verts + i] = col;
                }
            var t = new int[n * n * 6];
            int k = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * verts + i;
                    t[k++] = a;
                    t[k++] = a + verts;
                    t[k++] = a + 1;
                    t[k++] = a + 1;
                    t[k++] = a + verts;
                    t[k++] = a + verts + 1;
                }
            return (v, c, t);
        }
    }
}
