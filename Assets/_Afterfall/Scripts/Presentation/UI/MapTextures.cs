using System;
using System.Threading;
using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// Textures shared by the world map and the minimap: the cartographic overview of the whole
    /// region (rendered once from the layout on a worker thread by <see cref="MapRasterizer"/>,
    /// never by a camera) and the fog-of-war mask from <see cref="ExplorationState"/>, rebuilt
    /// only when exploration changes.
    /// </summary>
    public sealed class MapTextures : System.IDisposable
    {
        /// <summary>Overview resolution limit; at 512 m this is 0.5 m per pixel.</summary>
        public const int MaxOverview = 2048;

        /// <summary>Coarser than this (metres per pixel) the first overview leaves the houses out: each would fill more than its street.</summary>
        private const float HousesFrom = 12f;

        /// <summary>Metres over which the local detail map fades into the overview under it.</summary>
        private const int DetailFade = 96;

        private readonly WorldState _world;
        private volatile byte[] _rendered, _first;
        private Texture2D _coarse;
        private volatile Exception _failed;
        private Thread _thread;
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private System.Threading.Tasks.Task _detail;
        private int _fogVersion = -1;
        private bool _fogHidden;
        private Color32[] _fogPixels;

        public MapTextures(WorldState world)
        {
            _world = world;
            WorldLayout layout = world.Layout;
            OverviewSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(layout.Size / 0.5f)), 256, MaxOverview);
            int res = OverviewSize, first = layout.Size > 4096f ? 512 : 256;
            // The features are gathered here (a chunked world's lists grow on the main thread), then drawn
            // on one low-priority thread, so drawing the map never competes with the game's first frames.
            MapFeatures features = MapFeatures.Build(layout);
            _thread = new Thread(() =>
            {
                try
                {
                    // A coarse one first: it is there almost at once, and the full one takes seconds.
                    if (res > first)
                        _first = MapRasterizer.Render(layout, layout.Size / first > HousesFrom ? features.WithoutBuildings() : features, 0f, 0f, layout.Size, layout.Size, first, first, false, _stop.Token);
                    _rendered = MapRasterizer.Render(layout, features, 0f, 0f, layout.Size, layout.Size, res, res, false, _stop.Token);
                }
                catch (Exception e)
                {
                    _failed = e;
                }
            })
            {
                IsBackground = true,
                Priority = System.Threading.ThreadPriority.BelowNormal,
                Name = "Afterfall map"
            };
            _thread.Start();
        }

        public int OverviewSize { get; }

        // ------------------------------------------------------------------ local detail (chunked worlds)

        /// <summary>Side of the local detail map in metres (1 m per pixel) around the survivor in a chunked world.</summary>
        public const float DetailSize = 1024f;
        private const float DetailRecenter = 300f;

        /// <summary>A detailed map of the survivor's surroundings (streets and buildings); null outside chunked worlds or until drawn.</summary>
        public Texture2D Detail { get; private set; }

        /// <summary>South-west corner of <see cref="Detail"/> in world metres.</summary>
        public Vector2 DetailOrigin { get; private set; }

        private volatile byte[] _detailPixels;
        private Vector2 _detailPending;
        private volatile bool _detailBusy;
        private byte[] _detailSpare;
        private int _detailChunks = -1;
        private ulong _detailCoverage;
        private float _detailNext;

        // A 1 km tile spans up to three sectors per axis. Include the border on
        // both sides for roads, trees and buildings that cross a sector edge.
        // Generated sectors are deterministic, including after eviction.
        public static ulong DetailCoverage(WorldLayout layout, Vector2 origin)
        {
            int x0 = WorldLayout.ChunkOf(origin.x) - 1;
            int z0 = WorldLayout.ChunkOf(origin.y) - 1;
            int x1 = WorldLayout.ChunkOf(origin.x + DetailSize) + 1;
            int z1 = WorldLayout.ChunkOf(origin.y + DetailSize) + 1;
            ulong mask = 0;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    mask = (mask << 1) | (layout.HasChunk(x, z) ? 1UL : 0UL);
            return mask;
        }

        public static bool MovedBeyondDetail(Vec3 p, Vector2 origin, float size)
        {
            Vector2 centre = new Vector2(origin.x + DetailSize * 0.5f, origin.y + DetailSize * 0.5f);
            // Near a map edge the clamped detail texture cannot be centred on the player.
            // Compare reachable centres so a stationary player never requests the same map in a loop.
            float half = DetailSize * .5f;
            float cx = Mathf.Clamp(p.X, half, size - half);
            float cz = Mathf.Clamp(p.Z, half, size - half);
            return Mathf.Abs(cx - centre.x) > DetailRecenter || Mathf.Abs(cz - centre.y) > DetailRecenter;
        }

        private void UpdateDetail()
        {
            WorldLayout layout = _world.Layout;
            if (!layout.IsChunked || _world.Player == null) return;
            Vec3 p = _world.Player.Position;
            byte[] done = _detailPixels;
            if (done != null)
            {
                _detailPixels = null;
                _detailBusy = false;
                _detailSpare = done;
                // A teleport during rasterisation can make the completed tile obsolete.
                if (!MovedBeyondDetail(p, _detailPending, layout.Size))
                {
                    if (Detail == null)
                        Detail = new Texture2D((int)DetailSize, (int)DetailSize, TextureFormat.RGBA32, true, false) { name = "Local map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                    Detail.SetPixelData(done, 0);
                    Detail.Apply(true, false);
                    DetailOrigin = _detailPending;
                }
                else _detailChunks = -1;
            }
            if (_detailBusy) return;
            bool moved = Detail == null || MovedBeyondDetail(p, DetailOrigin, layout.Size);
            if (!moved)
            {
                if (layout.ChunkVersion == _detailChunks || Time.realtimeSinceStartup < _detailNext) return;
                // Distant skyline streaming should not rescan the city or upload another 4 MiB.
                if (_detailChunks >= 0 && DetailCoverage(layout, DetailOrigin) == _detailCoverage)
                {
                    _detailChunks = layout.ChunkVersion;
                    return;
                }
            }
            _detailNext = Time.realtimeSinceStartup + 8f;
            _detailChunks = layout.ChunkVersion;
            float x0 = Mathf.Clamp(Mathf.Round(p.X / 64f) * 64f - DetailSize * 0.5f, 0f, layout.Size - DetailSize);
            float z0 = Mathf.Clamp(Mathf.Round(p.Z / 64f) * 64f - DetailSize * 0.5f, 0f, layout.Size - DetailSize);
            MapFeatures features = MapFeatures.Build(layout, x0, z0, x0 + DetailSize, z0 + DetailSize);
            _detailPending = new Vector2(x0, z0);
            _detailCoverage = DetailCoverage(layout, _detailPending);
            _detailBusy = true;
            int n = (int)DetailSize;
            byte[] spare = _detailSpare;
            _detailSpare = null;
            _detail = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    byte[] drawn = MapRasterizer.Render(layout, features, x0, z0, x0 + DetailSize, z0 + DetailSize, n, n, false, _stop.Token, spare);
                    if (drawn != null) MapRasterizer.FadeEdges(drawn, n, n, DetailFade);
                    _detailPixels = drawn;
                }
                catch (Exception e)
                {
                    _failed = e;
                    _detailBusy = false;
                }
            });
        }

        /// <summary>The whole map: null for a moment, then coarse, then in full (<see cref="Ready"/>); poll <see cref="Update"/>.</summary>
        public Texture2D Overview => _full != null ? _full : _coarse;

        private Texture2D _full;

        /// <summary>Black where the player has not explored, clear where they have.</summary>
        public Texture2D Fog { get; private set; }

        /// <summary>Whether the map is drawn in full.</summary>
        public bool Ready => _full != null;
        public bool WorkersStopped => _thread == null && (_detail == null || _detail.IsCompleted);

        /// <summary>
        /// Developer view: draw the map without fog. Only the drawing changes; the saved
        /// exploration (what the survivor has actually discovered) is untouched.
        /// </summary>
        public bool RevealAll
        {
            get => _fogHidden;
            set
            {
                if (_fogHidden == value) return;
                _fogHidden = value;
                _fogVersion = -1;
            }
        }

        /// <summary>Uploads finished work and refreshes the fog. Call once per frame from the main thread.</summary>
        public void Update()
        {
            if (_thread == null) return;
            if (_failed != null)
            {
                Debug.LogException(_failed);
                _failed = null;
            }
            // The coarse one stays until the end: an element may still show it when the full one arrives.
            byte[] first = _first, done = _rendered;
            if (first != null)
            {
                _first = null;
                if (_full == null && done == null) _coarse = Upload(first, (int)Math.Sqrt(first.Length / 4));
            }
            if (_full == null && done != null)
            {
                _full = Upload(done, OverviewSize);
                _rendered = null;
            }
            UpdateDetail();
            ExplorationState ex = _world.Exploration;
            if (Fog == null)
            {
                Fog = new Texture2D(ex.CellsPerSide, ex.CellsPerSide, TextureFormat.RGBA32, false, false)
                {
                    name = "Map fog",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                _fogPixels = new Color32[ex.CellsPerSide * ex.CellsPerSide];
            }
            if (_fogVersion == ex.Version) return;
            _fogVersion = ex.Version;
            var fog = new Color32(28, 30, 32, 236);
            var clear = new Color32(28, 30, 32, 0);
            for (int i = 0; i < _fogPixels.Length; i++) _fogPixels[i] = _fogHidden || ex.Revealed[i] ? clear : fog;
            Fog.SetPixels32(_fogPixels);
            Fog.Apply(false, false);
        }

        private static Texture2D Upload(byte[] pixels, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "World map",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            tex.SetPixelData(pixels, 0);
            tex.Apply(true, true);
            return tex;
        }

        internal void FinishRendering()
        {
            if (_thread == null) return;
            _stop.Cancel();
            _thread.Join();
            _thread = null;
            _detail?.GetAwaiter().GetResult();
            _stop.Dispose();
        }

        public void Dispose()
        {
            FinishRendering();
            if (Detail != null) UnityEngine.Object.Destroy(Detail);
            if (_coarse != null) UnityEngine.Object.Destroy(_coarse);
            if (_full != null) UnityEngine.Object.Destroy(_full);
            if (Fog != null) UnityEngine.Object.Destroy(Fog);
        }
    }
}
