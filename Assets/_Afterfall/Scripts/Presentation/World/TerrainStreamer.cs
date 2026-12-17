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
    public sealed class TerrainStreamer : MonoBehaviour
    {
        /// <summary>Tiles whose nearest edge is within this distance of the survivor are kept.</summary>
        public const float LoadRadius = 700f;
        public const float UnloadRadius = 1100f;

        // Each background tile occupies one worker. A priority destination can split its rows.
        private const int MaxBackgroundPaints = 2;

        private sealed class Tile
        {
            public int X, Z;
            public Terrain Terrain;
            public Task<GroundWeights> Painting;
            public TerrainData Upload;
            public int NextMap;
        }

        private GameController _gc;
        private WorldLayout _layout;
        private int _seed;
        private Transform _root;
        private int _across;
        private readonly Dictionary<int, Tile> _tiles = new Dictionary<int, Tile>();
        private readonly GroundWeights.Pool _buffers = new GroundWeights.Pool();
        private readonly List<int> _drop = new List<int>();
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
            WorldBuilder.PrepareLayers();
        }

        private int Key(int x, int z) => z * _across + x;

        /// <summary>Builds every tile within <paramref name="radius"/> of a point now (load screens, teleports).</summary>
        public void BuildAround(Vector3 p, float radius)
        {
            p = p.ToWorld();
            var pending = new List<Tile>();
            ForTilesNear(p, radius, (x, z) =>
            {
                Tile t = Get(x, z);
                if (t.Terrain == null && t.Painting == null) t.Painting = Paint(x, z, true);
                if (t.Terrain == null) pending.Add(t);
            });
            foreach (Tile t in pending) while (!Advance(t)) { }
            Stitch();
        }

        /// <summary>True once the tile under a point is built (a teleport waits for this).</summary>
        public bool IsReadyAt(Vector3 p)
        {
            p = p.ToWorld();
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x / WorldBuilder.TileSize), 0, _across - 1), z = Mathf.Clamp(Mathf.FloorToInt(p.z / WorldBuilder.TileSize), 0, _across - 1);
            return _tiles.TryGetValue(Key(x, z), out Tile t) && t.Terrain != null;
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

        /// <summary>Starts painting the tiles around a point now (a teleport is about to go there).</summary>
        public void Prefetch(Vector3 p)
        {
            p = p.ToWorld();
            // Keep the destination's tiles while the camera is still far away (a teleport is waiting for them).
            _hold = p;
            _holdUntil = Time.unscaledTime + 6f;
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x / WorldBuilder.TileSize), 0, _across - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt(p.z / WorldBuilder.TileSize), 0, _across - 1);
            Tile t = Get(x, z);
            if (t.Terrain == null && t.Painting == null) t.Painting = Paint(x, z, destination: true);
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
                    layout.IntegrateReady(4);
                    if (!layout.HasChunk(x, z)) return null;
                }
            }
            int seed = _seed;
            float ox = x * WorldBuilder.TileSize, oz = z * WorldBuilder.TileSize;
            WorldBuilder.TileFeatures features = WorldBuilder.CollectFeatures(layout, ox, oz, WorldBuilder.TileSize);
            return Task.Run(() =>
            {
                var weights = WorldBuilder.PaintSplat(layout, seed, ox, oz, WorldBuilder.TileSize, features, now || destination, _buffers);
                weights.Heights = WorldBuilder.HeightSamples(layout.Height, x, z, weights.Heights);
                return weights;
            });
        }

        public float MaxUploadMs { get; private set; }
        public int AppliedTiles { get; private set; }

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
                t.Upload.SetHeights(0, 0, w.Heights);
                t.NextMap++;
                return false;
            }
            if (t.NextMap == 1)
            {
                WorldBuilder.SetTileLayers(t.Upload, _layout.Version, t.X, t.Z, w);
                t.NextMap++;
                return false;
            }
            if (t.NextMap - 2 < w.MapCount)
            {
                w.Upload(t.Upload, t.NextMap++ - 2);
                return false;
            }
            t.Terrain = WorldBuilder.ActivateTile(t.Upload, t.X, t.Z, _root);
            t.Upload = null;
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
        }

        private void OnDestroy()
        {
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

        private void Update()
        {
            if (_gc == null || _gc.Player == null) return;
            // Tiles stream around the camera and the survivor: they part in flight and strategic view,
            // and for a frame or two after a teleport, and the ground under the survivor must stay.
            Vector3 survivor = _gc.Player.transform.position.ToWorld();
            Vector3 p = _gc.CameraRig != null && _gc.CameraRig.Camera != null ? _gc.CameraRig.Camera.transform.position.ToWorld() : survivor;
            // Upload at most one finished tile per frame; uploading is the costly main-thread part.
            Tile ready = null;
            int painting = 0;
            Vector3 focus = Time.unscaledTime < _holdUntil ? _hold : survivor;
            float nearest = float.PositiveInfinity;
            _drop.Clear();
            foreach (Tile t in _tiles.Values)
            {
                if (t.Painting == null) continue;
                if (t.Painting.IsCompletedSuccessfully)
                {
                    float x = t.X * WorldBuilder.TileSize, z = t.Z * WorldBuilder.TileSize;
                    // A previous destination may finish after a long jump. Discard its weights
                    // without uploading textures, building physics or dirtying the new NavMesh.
                    if (!Near(survivor, x, z, UnloadRadius) && !Near(p, x, z, UnloadRadius) &&
                        !Near(focus, x, z, LoadRadius))
                    {
                        _drop.Add(Key(t.X, t.Z));
                        continue;
                    }
                }
                painting++;
                if (!t.Painting.IsCompleted) continue;
                float dx = (t.X + 0.5f) * WorldBuilder.TileSize - focus.x;
                float dz = (t.Z + 0.5f) * WorldBuilder.TileSize - focus.z;
                float distance = dx * dx + dz * dz;
                if (distance < nearest) { nearest = distance; ready = t; }
            }
            foreach (int key in _drop)
            {
                _buffers.Return(_tiles[key].Painting.Result);
                Discard(_tiles[key]);
                _tiles.Remove(key);
            }
            PaintingTiles = painting;
            if (ready != null)
            {
                double start = Time.realtimeSinceStartupAsDouble;
                if (Advance(ready))
                {
                    painting--;
                    Stitch();
                }
                MaxUploadMs = Mathf.Max(MaxUploadMs, (float)((Time.realtimeSinceStartupAsDouble - start) * 1000));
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
                    Destroy(_tiles[retire].Terrain.gameObject);
                    _tiles.Remove(retire);
                    TileRevision++;
                    Stitch();
                }
            }
            _scan -= Time.unscaledDeltaTime;
            if (_scan > 0f) return;
            _scan = 0.5f;
            System.Action<int, int> load = (x, z) =>
            {
                if (painting >= MaxBackgroundPaints) return;
                Tile t = Get(x, z);
                if (t.Terrain != null || t.Painting != null) return;
                t.Painting = Paint(x, z);
                if (t.Painting != null) painting++;
            };
            ForTilesNear(survivor, LoadRadius, load);
            var vehicle = _gc.Player.Vehicle;
            if (vehicle != null && Mathf.Abs(vehicle.ForwardSpeed) > 10f)
            {
                Vector3 ahead = survivor + vehicle.transform.forward * Mathf.Clamp(vehicle.ForwardSpeed * 6f, -240f, 240f);
                ForTilesNear(ahead, LoadRadius, load);
            }
            if (Flat(p - survivor) > 50f) ForTilesNear(p, LoadRadius, load);
        }

        private static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

        private static bool Near(Vector3 p, float x0, float z0, float radius)
        {
            float dx = Mathf.Max(0f, Mathf.Max(x0 - p.x, p.x - (x0 + WorldBuilder.TileSize)));
            float dz = Mathf.Max(0f, Mathf.Max(z0 - p.z, p.z - (z0 + WorldBuilder.TileSize)));
            return dx * dx + dz * dz <= radius * radius;
        }

        private void Stitch()
        {
            foreach (Tile t in _tiles.Values)
            {
                if (t.Terrain == null) continue;
                t.Terrain.SetNeighbors(TerrainAt(t.X - 1, t.Z), TerrainAt(t.X, t.Z + 1), TerrainAt(t.X + 1, t.Z), TerrainAt(t.X, t.Z - 1));
            }
        }

        private Terrain TerrainAt(int x, int z) => x >= 0 && z >= 0 && x < _across && z < _across && _tiles.TryGetValue(Key(x, z), out Tile t) ? t.Terrain : null;

    }
}
