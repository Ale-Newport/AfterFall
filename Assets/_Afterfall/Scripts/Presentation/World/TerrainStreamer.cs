using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The ground as 512 m terrain tiles built around the survivor: tiles near the start are built
    /// before play begins, others are painted on worker threads and uploaded a tile at a time as
    /// the survivor approaches, and far ones are released. Neighbouring tiles are stitched so LOD
    /// seams never open. A 512 m map is a single tile, built at load as before.
    /// </summary>
    public sealed partial class TerrainStreamer : MonoBehaviour
    {
        /// <summary>Tiles whose nearest edge is within this distance of the survivor are kept.</summary>
        // Cover the diagonal of the 512 m navigation window even at the
        // 80 m recenter threshold. The driving corridor gets priority below.
        public const float LoadRadius = 480f;
        public const float UnloadRadius = 720f;

        /// <summary>The ground that must be there before the survivor arrives somewhere at once (m): nobody lands beside a hole in the world.</summary>
        public const float ArrivalRadius = 160f;

        // Each background tile occupies one worker. A priority destination can split its rows.
        private const int MaxBackgroundPaints = 2;

        private sealed class Tile
        {
            public int X, Z;
            public Terrain Terrain;
            public Task<GroundWeights> Painting;
            public volatile bool Abandoned;
            public TerrainData Upload;
            public GroundTile Ground;
            public int NextRow, NextMap;
            public byte[] Surfaces;
        }

        private GameController _gc;
        private WorldLayout _layout;
        private int _seed;
        private Transform _root;
        private int _across;
        private readonly Dictionary<int, Tile> _tiles = new Dictionary<int, Tile>();
        private readonly GroundWeights.Pool _buffers = new GroundWeights.Pool();
        private readonly List<int> _drop = new List<int>();
        private readonly List<(float Rank, int X, int Z)> _requests = new List<(float, int, int)>(48);
        private float _scan;
        private Vector3 _hold;
        private float _holdUntil = -1f;

        public int LoadedTiles
        {
            get
            {
                int n = 0;
                foreach (Tile t in _tiles.Values)
                    if (t.Terrain != null) n++;
                return n;
            }
        }

        public int TotalTiles => _across * _across;

        /// <summary>Counts tiles built, so the NavMesh window knows to take in new ground.</summary>
        public int Version { get; private set; }
        public int PaintingTiles { get; private set; }
        public int TileRevision { get; private set; }

        // One texel per sector lets the horizon mesh yield only where detailed ground is resident.
        public void CopyLoadedTiles(byte[] mask)
        {
            System.Array.Clear(mask, 0, mask.Length);
            foreach (var pair in _tiles)
                if (pair.Value.Terrain != null) mask[pair.Key] = byte.MaxValue;
        }

        public void Initialize(GameController gc, WorldLayout layout, int seed, Transform root)
        {
            _gc = gc;
            _layout = layout;
            _seed = seed;
            _root = root;
            _across = WorldBuilder.TilesAcross(layout);
            GroundSurfaces.Prepare();
        }

        private int Key(int x, int z) => z * _across + x;

        /// <summary>Builds every tile within <paramref name="radius"/> of a point now (load screens, teleports).</summary>
        public System.Collections.IEnumerator BuildAround(Vector3 p, float radius)
        {
            p = p.ToWorld();
            var pending = new List<Tile>();
            ForTilesNear(p, radius, (x, z) =>
            {
                Tile t = Get(x, z);
                if (t.Terrain == null && t.Painting == null) t.Painting = Paint(x, z, true);
                if (t.Terrain == null) pending.Add(t);
            });
            // Allow input and the loading UI to repaint while workers run. Only upload one stage per frame.
            while (pending.Count != 0)
            {
                for (int i = 0; i < pending.Count; i++)
                {
                    var t = pending[i];
                    if (!t.Painting.IsCompleted) continue;
                    if (Advance(t)) pending.RemoveAt(i);
                    break;
                }
                yield return null;
            }
            Stitch();
        }

        /// <summary>True once the tile under a point is built (a teleport waits for this).</summary>
        public bool IsReadyAt(Vector3 p)
        {
            p = p.ToWorld();
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x / WorldBuilder.TileSize), 0, _across - 1), z = Mathf.Clamp(Mathf.FloorToInt(p.z / WorldBuilder.TileSize), 0, _across - 1);
            return _tiles.TryGetValue(Key(x, z), out Tile t) && t.Terrain != null;
        }

        /// <summary>True once every tile within <paramref name="radius"/> of a point is built.</summary>
        public bool IsReadyAround(Vector3 p, float radius)
        {
            bool ready = true;
            ForTilesNear(p.ToWorld(), radius, (x, z) => ready &= _tiles.TryGetValue(Key(x, z), out Tile t) && t.Terrain != null);
            return ready;
        }

        /// <summary>Reports which part of a requested tile is holding up a developer teleport.</summary>
        public string LoadingStatus(Vector3 position)
        {
            Vector3 world = position.ToWorld();
            int x = WorldLayout.ChunkOf(world.x), z = WorldLayout.ChunkOf(world.z);
            _tiles.TryGetValue(Key(x, z), out Tile t);
            string terrain = t?.Terrain != null ? "resident" : t?.Painting != null ? t.Painting.Status.ToString() : "not started";
            return $"tile {x},{z}, sector generated {_layout.HasChunk(x, z)}, pending sectors {_layout.PendingChunks}, paint {terrain}, active paints {PaintingTiles}";
        }

        /// <summary>
        /// Starts painting the tile under a point now, and with <paramref name="around"/> every tile within that many metres
        /// (somebody is about to arrive there).
        /// </summary>
        public void Prefetch(Vector3 p, float around = 0f)
        {
            p = p.ToWorld();
            // Keep the destination's tiles while the camera is still far away (a teleport is waiting for them).
            _hold = p;
            _holdUntil = Time.unscaledTime + 6f;
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x / WorldBuilder.TileSize), 0, _across - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt(p.z / WorldBuilder.TileSize), 0, _across - 1);
            PaintNow(x, z);
            if (around > 0f) ForTilesNear(p, around, PaintNow);
        }

        private void PaintNow(int x, int z)
        {
            Tile t = Get(x, z);
            if (t.Terrain != null || t.Painting != null) return;
            if (_layout.IsChunked && !_layout.HasChunk(x, z)) _layout.IntegrateReady(4);
            t.Painting = Paint(x, z, destination: true);
        }

        private Tile Get(int x, int z)
        {
            int k = Key(x, z);
            if (!_tiles.TryGetValue(k, out Tile t)) _tiles[k] = t = new Tile { X = x, Z = z };
            return t;
        }

        /// <summary>
        /// Starts painting a tile on a worker. In a chunked world the tile's chunk must exist first (its
        /// streets and buildings are painted): returns null and asks for it unless <paramref name="now"/>.
        /// </summary>
        private Task<GroundWeights> Paint(int x, int z, bool now = false, bool destination = false)
        {
            WorldLayout layout = _layout;
            if (layout.IsChunked && !layout.HasChunk(x, z))
            {
                if (now) layout.EnsureChunk(x, z);
                else
                {
                    layout.RequestChunk(x, z, destination);
                    return null;
                }
            }
            int seed = _seed;
            float ox = x * WorldBuilder.TileSize, oz = z * WorldBuilder.TileSize;
            WorldBuilder.TileFeatures features = WorldBuilder.CollectFeatures(layout, ox, oz, WorldBuilder.TileSize);
            Tile tile = Get(x, z);
            var pool = _buffers;
            GroundWeights Prepare()
            {
                var weights = WorldBuilder.PaintSplat(layout, seed, ox, oz, WorldBuilder.TileSize, features,
                    false, pool, () => tile.Abandoned);
                if (weights == null) return null;
                weights.Heights = WorldBuilder.HeightSamples(layout.Height, x, z, weights.Heights);
                tile.Surfaces = Survey(weights);
                return weights;
            }
            // Do not queue the requested landing behind distant facades or other background paints.
            return destination ? Task.Factory.StartNew(Prepare, System.Threading.CancellationToken.None,
                TaskCreationOptions.LongRunning, TaskScheduler.Default) : Task.Run(Prepare);
        }

        public float MaxUploadMs { get; private set; }
        public string SlowestStage { get; private set; } = "none";
        public int AppliedTiles { get; private set; }

        // Only the active upload owns this scratch band during a call. A destination
        // change may interleave two unfinished tiles, so each keeps its own row cursor.
        private float[,] _heightBand;

        /// <summary>Copies one height band on the main thread. Start at row zero and sync once complete.</summary>
        public static bool UploadRows(TerrainData data, float[,] heights, ref float[,] band, ref int row)
        {
            const int side = TiledHeightField.TileCells + 1;
            const int rows = side / 3;
            if (heights.GetLength(0) != side || side % rows != 0)
            {
                data.SetHeightsDelayLOD(0, 0, heights);
                return true;
            }
            band ??= new float[rows, side];
            System.Buffer.BlockCopy(heights, row * side * sizeof(float), band, 0, band.Length * sizeof(float));
            data.SetHeightsDelayLOD(0, row, band);
            row += rows;
            return row == side;
        }

        private bool Advance(Tile t)
        {
            GroundWeights w = t.Painting.Result;
            if (t.Upload == null)
            {
                t.Upload = WorldBuilder.StartTile(_layout, w);
                return false;
            }
            if (t.NextMap == 0)
            {
                if (UploadRows(t.Upload, w.Heights, ref _heightBand, ref t.NextRow)) t.NextMap++;
                return false;
            }
            if (t.NextMap == 1)
            {
                // Commit LOD once, before any renderer or collider can reference this data.
                t.Upload.SyncHeightmap();
                t.NextMap++;
                return false;
            }
            if (t.NextMap == 2)
            {
                t.Ground ??= WorldBuilder.StartGround(_layout, t.X, t.Z, w);
                if (t.Ground != null) t.NextMap++;
                return false;
            }
            if (t.NextMap - 3 < w.MapCount)
            {
                t.Ground.Upload(w, t.NextMap++ - 3);
                return false;
            }
            t.Terrain = WorldBuilder.ActivateTile(t.Upload, t.Ground, t.X, t.Z, _root);
            t.Upload = null;
            t.Ground = null;
            t.Painting = null;
            _buffers.Return(w);
            AppliedTiles++;
            Version++;
            TileRevision++;
            _gc.MarkNavDirty(new Rect(t.X * WorldBuilder.TileSize, t.Z * WorldBuilder.TileSize, WorldBuilder.TileSize, WorldBuilder.TileSize));
            return true;
        }

        private static void Discard(Tile t)
        {
            if (t.Upload == null) return;
            foreach (Texture2D map in t.Upload.alphamapTextures) Destroy(map);
            Destroy(t.Upload);
            t.Upload = null;
            t.Ground?.Release();
            t.Ground = null;
        }

        internal void FinishPainting()
        {
            PaintingTiles = 0;
            foreach (Tile t in _tiles.Values) t.Abandoned = true;
            foreach (Tile t in _tiles.Values)
            {
                if (t.Painting != null)
                {
                    try
                    {
                        var weights = t.Painting.GetAwaiter().GetResult();
                        if (weights != null) _buffers.Return(weights);
                    }
                    catch (System.OperationCanceledException) { }
                    catch (System.Exception e) { Debug.LogException(e); }
                    t.Painting = null;
                }
            }
        }

        private void OnDestroy()
        {
            FinishPainting();
            foreach (Tile t in _tiles.Values) Discard(t);
        }

        private void ForTilesNear(Vector3 p, float radius, System.Action<int, int> each)
        {
            float ts = WorldBuilder.TileSize;
            int xa = Mathf.Max(0, Mathf.FloorToInt((p.x - radius) / ts)), xb = Mathf.Min(_across - 1, Mathf.FloorToInt((p.x + radius) / ts));
            int za = Mathf.Max(0, Mathf.FloorToInt((p.z - radius) / ts)), zb = Mathf.Min(_across - 1, Mathf.FloorToInt((p.z + radius) / ts));
            for (int z = za; z <= zb; z++)
                for (int x = xa; x <= xb; x++)
                    if (Near(p, x * ts, z * ts, radius)) each(x, z);
        }

        // A negative rank reserves priority for the ground beneath the survivor and then
        // the actual sectors crossed by the vehicle. A nearby tile behind it can wait.
        public static float TileRank(Vector3 position, Vector3 velocity, int x, int z)
        {
            float size = WorldBuilder.TileSize;
            float dx = position.x - x * size, dz = position.z - z * size;
            if (dx >= 0 && dz >= 0 && dx < size && dz < size) return -size * 2;
            velocity.y = 0;
            if (velocity.sqrMagnitude > 1f)
            {
                float horizon = Mathf.Clamp(velocity.magnitude * 22f, 160f, size - 1f);
                var bounds = new Bounds(new Vector3(size * .5f, 0, size * .5f), new Vector3(size, 2, size));
                var ray = new Ray(new Vector3(dx, 0, dz), velocity);
                if (bounds.IntersectRay(ray, out float enter) && enter <= horizon) return enter - size;
            }
            dx = Mathf.Max(0, Mathf.Max(-dx, dx - size));
            dz = Mathf.Max(0, Mathf.Max(-dz, dz - size));
            return dx * dx + dz * dz;
        }

        private void Update()
        {
            if (_gc == null || _gc.Player == null) return;
            // Tiles stream around the camera and the survivor: they part in flight and strategic view,
            // and for a frame or two after a teleport, and the ground under the survivor must stay.
            Vector3 survivor = _gc.Player.transform.position.ToWorld();
            Vector3 p = _gc.CameraRig != null && _gc.CameraRig.Camera != null ? _gc.CameraRig.Camera.transform.position.ToWorld() : survivor;
            var vehicle = _gc.Player.Vehicle;
            Vector3 velocity = vehicle != null ? vehicle.transform.forward * vehicle.ForwardSpeed : Vector3.zero;
            // Upload one stage per frame. An explicit destination takes precedence during a jump.
            Tile ready = null;
            int painting = 0;
            Vector3 focus = Time.unscaledTime < _holdUntil ? _hold : survivor;
            float nearest = float.PositiveInfinity;
            _drop.Clear();
            foreach (Tile t in _tiles.Values)
            {
                if (t.Painting == null) continue;
                float tx = t.X * WorldBuilder.TileSize, tz = t.Z * WorldBuilder.TileSize;
                if (!Near(survivor, tx, tz, UnloadRadius) && !Near(p, tx, tz, UnloadRadius) &&
                    !Near(focus, tx, tz, LoadRadius)) t.Abandoned = true;
                // Count abandoned workers until they stop. Never recycle a live writer's buffers.
                if (t.Painting.IsFaulted || t.Painting.IsCanceled)
                {
                    if (t.Painting.Exception != null) Debug.LogException(t.Painting.Exception);
                    t.Painting = null;
                    _drop.Add(Key(t.X, t.Z));
                    continue;
                }
                if (t.Abandoned && t.Painting.IsCompletedSuccessfully)
                {
                    _drop.Add(Key(t.X, t.Z));
                    continue;
                }
                painting++;
                if (!t.Painting.IsCompleted || t.Abandoned) continue;
                float distance = TileRank(survivor, velocity, t.X, t.Z);
                if (Time.unscaledTime < _holdUntil && WorldLayout.ChunkOf(focus.x) == t.X &&
                    WorldLayout.ChunkOf(focus.z) == t.Z) distance = float.NegativeInfinity;
                if (distance < nearest) { nearest = distance; ready = t; }
            }
            foreach (int key in _drop)
            {
                var weights = _tiles[key].Painting?.Result;
                if (weights != null) _buffers.Return(weights);
                Discard(_tiles[key]);
                _tiles.Remove(key);
            }
            PaintingTiles = painting;
            if (ready != null)
            {
                double start = Time.realtimeSinceStartupAsDouble;
                int stage = ready.Upload == null ? -1 : ready.NextMap;
                bool activated = Advance(ready);
                if (activated)
                {
                    painting--;
                    Stitch(ready);
                }
                float ms = (float)((Time.realtimeSinceStartupAsDouble - start) * 1000);
                _gc.RecordStreamingTime(ms);
                if (ms > MaxUploadMs)
                {
                    MaxUploadMs = ms;
                    SlowestStage = activated ? "activate" : stage < 0 ? "allocate" :
                        stage == 0 ? "heights" : stage == 1 ? "sync" : stage == 2 ? "layers" : "weights";
                }
            }
            // A bake still reads the previous terrain's collision data. Retire at most
            // one distant terrain per frame and only after the reader has finished.
            if (ready == null && !_gc.NavBaking)
            {
                int retire = -1;
                foreach (var pair in _tiles)
                {
                    Tile t = pair.Value;
                    if (t.Terrain == null) continue;
                    float x = t.X * WorldBuilder.TileSize, z = t.Z * WorldBuilder.TileSize;
                    if (Near(survivor, x, z, UnloadRadius) || Near(p, x, z, UnloadRadius) ||
                        Near(focus, x, z, LoadRadius)) continue;
                    retire = pair.Key;
                    break;
                }
                if (retire >= 0)
                {
                    Tile old = _tiles[retire];
                    Destroy(old.Terrain.gameObject);
                    _tiles.Remove(retire);
                    TileRevision++;
                    Stitch(old);
                }
            }
            _scan -= Time.unscaledDeltaTime;
            if (_scan > 0f) return;
            _scan = 0.5f;
            RequestTerrain(survivor, p, velocity, painting);
        }

        private void RequestTerrain(Vector3 survivor, Vector3 cameraPosition, Vector3 velocity, int painting)
        {
            // Harvest once per scan, even when many requested sectors are still missing.
            if (_layout.IsChunked && _layout.PendingChunks > 0) _layout.IntegrateReady(4);
            // Rank before spending either paint slot. Row order used to fill both slots
            // southwest of the car before the forward request could even be considered.
            _requests.Clear();
            void Offer(int x, int z)
            {
                if (_tiles.TryGetValue(Key(x, z), out Tile t) && (t.Terrain != null || t.Painting != null)) return;
                _requests.Add((TileRank(survivor, velocity, x, z), x, z));
            }
            // Do not fill the queue at the departure point while the destination
            // is loading. Prefetch already reserves the destination itself.
            if (Time.unscaledTime < _holdUntil && Flat(_hold - survivor) > UnloadRadius) return;
            ForTilesNear(survivor, LoadRadius, Offer);
            if (Flat(cameraPosition - survivor) > 50f)
                ForTilesNear(cameraPosition, LoadRadius, (x, z) =>
                {
                    if (!Near(survivor, x * WorldBuilder.TileSize, z * WorldBuilder.TileSize, LoadRadius)) Offer(x, z);
                });
            _requests.Sort();
            foreach (var request in _requests)
            {
                bool priority = request.Rank < 0;
                if (painting >= MaxBackgroundPaints + (priority ? 1 : 0)) break;
                var work = Paint(request.X, request.Z, destination: priority);
                if (work == null) continue;
                Get(request.X, request.Z).Painting = work;
                painting++;
            }
        }

        private static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

        private static bool Near(Vector3 p, float x0, float z0, float radius)
        {
            float dx = Mathf.Max(0f, Mathf.Max(x0 - p.x, p.x - (x0 + WorldBuilder.TileSize)));
            float dz = Mathf.Max(0f, Mathf.Max(z0 - p.z, p.z - (z0 + WorldBuilder.TileSize)));
            return dx * dx + dz * dz <= radius * radius;
        }

        private void Stitch(Tile change = null)
        {
            // Only this tile and its four direct neighbours can have changed.
            // Reassigning the whole ring invalidates unrelated terrain LODs.
            foreach (Tile t in _tiles.Values)
            {
                if (t.Terrain == null || change != null &&
                    Mathf.Abs(t.X - change.X) + Mathf.Abs(t.Z - change.Z) > 1) continue;
                t.Terrain.SetNeighbors(TerrainAt(t.X - 1, t.Z), TerrainAt(t.X, t.Z + 1), TerrainAt(t.X + 1, t.Z), TerrainAt(t.X, t.Z - 1));
            }
        }

        private Terrain TerrainAt(int x, int z) => x >= 0 && z >= 0 && x < _across && z < _across && _tiles.TryGetValue(Key(x, z), out Tile t) ? t.Terrain : null;

    }
}
