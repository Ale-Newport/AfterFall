using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Draws every tree of the countryside. They are not objects: each tile of 512 m keeps its trees in still arrays,
    /// sorted into cells, and each frame those in view are drawn as instances of a few shared meshes in three levels of
    /// detail. Farther off, to <see cref="Radius"/>, cards with pictures of the same trees stand for them, merged into one
    /// mesh for every 128 m. A tree that gets another level changes into it within a moment and then stays as it is, however
    /// long somebody looks at it from there. The trees that can be cut are resource nodes, whose views hold
    /// the colliders; what the world says is felled falls over here and is gone.
    /// </summary>
    [DefaultExecutionOrder(200)] // after the camera has moved
    public sealed partial class Woods : MonoBehaviour
    {
        /// <summary>How far trees are drawn, and how far a tile is kept.</summary>
        public const float Radius = 1250f, Drop = 1450f;
        private const int Cells = 8, Parts = 4, Levels = WoodsKit.Levels, MostInBatch = 480; // cells of 64 m, parts of 128 m
        private const float CellSize = WorldLayout.ChunkSize / Cells, PartSize = WorldLayout.ChunkSize / Parts;
        /// <summary>Where the crown begins in the picture of an oak, out of 255.</summary>
        private const byte CrownFrom = 100;

        /// <summary>One tree: its place in the world, turn times size, height, and what it looks like.</summary>
        private struct Stand
        {
            public float X, Y, Z, Cos, Sin, Tall, Height, Reach;
            public short Model;
            public byte Turn;
            public bool Gone;
            /// <summary>For a bush of a hedge or a forest's edge: whose picture its card shows, plus one. 0: it has no card.</summary>
            public byte Picture;
            /// <summary>Its slot among the plants between the resource nodes; -1: it is a node.</summary>
            public int Plant;
            /// <summary>The level it is drawn in and the one it had before, when it changed, and the last frame it was in the picture.</summary>
            public byte Level, From;
            /// <summary>How the ground falls away under a patch of undergrowth, east and north, in hundredths.</summary>
            public sbyte LeanX, LeanZ;
            public float Turned;
            public int Frame;
        }

        private sealed class Grove
        {
            public Stand[] Stands;
            public readonly int[] First = new int[Cells * Cells + 1];
            public readonly float[] Low = new float[Cells * Cells], High = new float[Cells * Cells];
            public CardMesh[] Cards;
        }

        private sealed class CardMesh
        {
            public Vector3[] Feet;
            public Vector4[] Corners;
            public Color32[] Kinds;
            public ushort[] Triangles;
            public Bounds Bounds;
        }

        private sealed class Tile
        {
            public int X, Z;
            public Grove Grove;
            public Task<Grove> Pending;
            /// <summary>The undergrowth, while the camera is near.</summary>
            public Grove Floor;
            public Task<Grove> FloorPending;
            public GameObject Root;
            public readonly Renderer[] Far = new Renderer[Parts * Parts];
            public readonly bool[] Stale = new bool[Parts * Parts];
            public int Built, StaleParts;
        }

        private sealed class Batch
        {
            public Matrix4x4[] Poses = new Matrix4x4[16];
            public int Count;
            public Vector3 Low, High;
        }

        private GameController _gc;
        private bool _byTorch;
        private WorldLayout _layout;
        private Transform _root;
        private readonly Dictionary<long, Tile> _tiles = new Dictionary<long, Tile>();
        private readonly List<Tile> _near = new List<Tile>();
        private readonly List<long> _drop = new List<long>();
        private readonly List<(float Away, int X, int Z)> _wanted = new List<(float, int, int)>();
        // Ways to draw a model: whole, only for its shadow, coming in one of a few steps, going in one of them.
        private const int Steps = 6, Whole = 0, Shade = 1, Coming = 2, Going = Coming + Steps, Ways = Going + Steps;
        /// <summary>Seconds in which one level takes the place of another.</summary>
        private const float Change = 0.4f;
        /// <summary>The level of a tree that is not drawn at all.</summary>
        private const byte None = Levels;
        private readonly Batch[] _batches = new Batch[WoodsKit.Models * Levels * Ways];
        private readonly List<int> _used = new List<int>();
        private readonly Plane[] _planes = new Plane[6];
        private readonly MaterialPropertyBlock[] _fades = new MaterialPropertyBlock[Ways];
        private readonly float[] _limits = new float[Levels];
        private float _scan, _gust = 0.3f, _shrubsGone, _workGone, _shadowReach, _cardsFrom, _zoom = 1f, _now;
        private int _quality = -1, _frame;

        private static readonly int GustId = Shader.PropertyToID("_AfterfallGust"), EyeId = Shader.PropertyToID("_AfterfallWoodsEye"), FarId = Shader.PropertyToID("_AfterfallWoodsFar"), LowId = Shader.PropertyToID("_AfterfallWoodsLow"), FadeId = Shader.PropertyToID("_WoodFade");

        /// <summary>Trees and bushes drawn in the last frame by level of detail, those drawn only for their shadow, and the draws they took (diagnostics, the tour).</summary>
        public readonly int[] Drawn = new int[Levels];
        public int ShadowsOnly { get; private set; }
        public int Draws { get; private set; }
        public int ChunkCount => _tiles.Count;
        /// <summary>Cells of 128 m whose trees are shown as cards.</summary>
        public int VisibleCells { get; private set; }

        private double _worst;

        /// <summary>The longest these woods kept a frame waiting since this was last asked, in milliseconds (diagnostics, the tour).</summary>
        public double TakeWorstMs()
        {
            double worst = _worst;
            _worst = 0.0;
            return worst;
        }

        /// <summary>Whether everything around the camera has grown.</summary>
        public bool Settled { get; private set; }

        // Where the survivor is about to be put down: grown like the surroundings of the camera, and kept until they are there.
        private Vector3 _ahead;
        private float _aheadUntil;
        private int _askedIn = -10;
        private static readonly double Tick = 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        /// <summary>
        /// Grows the woods round a place the survivor is about to see (Unity's coordinates). True once every tree within
        /// <paramref name="sight"/> of it stands, near by as well as in the distance; call it every frame until then, and as
        /// long as they are on their way.
        /// </summary>
        public bool StandAround(Vector3 place, float sight)
        {
            _ahead = place.ToWorld();
            _aheadUntil = Time.unscaledTime + 6f;
            _askedIn = Time.frameCount;
            int last = Across - 1;
            bool all = true;
            for (int z = Mathf.Max(0, WorldLayout.ChunkOf(_ahead.z - sight)); z <= Mathf.Min(last, WorldLayout.ChunkOf(_ahead.z + sight)); z++)
                for (int x = Mathf.Max(0, WorldLayout.ChunkOf(_ahead.x - sight)); x <= Mathf.Min(last, WorldLayout.ChunkOf(_ahead.x + sight)); x++)
                {
                    if (TileDistance(_ahead, x, z) > sight) continue;
                    if (_tiles.TryGetValue(ChunkContent.ChunkKey(x, z), out Tile t) && t.Grove != null && t.Built == Parts * Parts && (t.Floor != null || TileDistance(_ahead, x, z) > 80f)) continue;
                    all = false;
                    // The streaming of the land stands still behind a loading page, and it only knows where the survivor is now.
                    if (_layout.IsChunked) _layout.RequestChunk(x, z);
                }
            return all;
        }

        /// <summary>Whether somebody waits behind a loading page for the woods: then they may take their time in every frame.</summary>
        private bool Awaited => Time.frameCount - _askedIn <= 2;

        public void Initialize(GameController gc, WorldLayout layout, Transform root)
        {
            _gc = gc;
            _layout = layout;
            _root = root;
            for (int i = 0; i < Steps; i++)
            {
                float share = (i + 0.5f) / Steps;
                (_fades[Coming + i] = new MaterialPropertyBlock()).SetVector(FadeId, new Vector4(share, 0f, 0f, -1f));
                (_fades[Going + i] = new MaterialPropertyBlock()).SetVector(FadeId, new Vector4(1f, share, 0f, -1f));
            }
            WoodsKit.Get(0, 0);
            Scan(Focus());
        }

        private void OnDestroy()
        {
            // Without this nothing fades: models shown elsewhere are always whole.
            Shader.SetGlobalVector(EyeId, Vector4.zero);
        }

        private Vector3 Focus()
        {
            if (_gc.CameraRig != null && _gc.CameraRig.Camera != null) return _gc.CameraRig.Camera.transform.position.ToWorld();
            Vec3 p = _gc.Session.World.Player.Position;
            return new Vector3(p.X, p.Y, p.Z);
        }

        /// <summary>How far each level reaches at the chosen quality.</summary>
        private void Reach()
        {
            int level = QualitySettings.GetQualityLevel();
            if (level == _quality) return;
            _quality = level;
            _limits[0] = level == 0 ? 8f : level == 1 ? 15f : level == 2 ? 24f : 34f;
            _limits[1] = level == 0 ? 26f : level == 1 ? 42f : level == 2 ? 64f : 90f;
            _limits[2] = level == 0 ? 72f : level == 1 ? 105f : level == 2 ? 132f : 185f;
            _shrubsGone = level == 0 ? 38f : level == 1 ? 70f : level == 2 ? 105f : 150f;
            // Who looks for berries, wood or stone sees them from farther off than the bushes between them.
            _workGone = level == 0 ? 120f : level == 1 ? 160f : level == 2 ? 200f : 260f;
            // On the floor of a wood the eye never gets far.
            _floorGone = level == 0 ? 26f : level == 1 ? 44f : level == 2 ? 68f : 95f;
            _shadowReach = level == 0 ? 50f : level == 1 ? 80f : level == 2 ? 120f : 180f;
            // The cards are there a little before the last level begins to go, so it always goes in front of its own picture.
            _cardsFrom = _limits[2] - Mathf.Min(10f, _limits[2] * 0.12f);
            float low = _shrubsGone - Mathf.Min(10f, _shrubsGone * 0.12f);
            Shader.SetGlobalVector(FarId, new Vector4(_cardsFrom, _cardsFrom + 0.01f, Radius * 0.92f, Radius));
            Shader.SetGlobalVector(LowId, new Vector4(low, low + 0.01f, Radius * 0.5f, Radius * 0.6f));
        }

        private void LateUpdate()
        {
            if (_gc == null || !_gc.Running || _gc.CameraRig == null || _gc.CameraRig.Camera == null) return;
            Reach();
            Camera view = _gc.CameraRig.Camera;
            Vector3 eye = view.transform.position;
            // A long lens brings distant trees close.
            float zoom = _zoom = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) / 0.577f;
            _now = Time.unscaledTime;
            _frame = Time.frameCount;
            Shader.SetGlobalVector(EyeId, new Vector4(eye.x, eye.y, eye.z, zoom));
            WeatherReadout weather = WeatherReadout.Of(_gc.Session.World);
            float t = Time.time, blow = (0.3f + 0.4f * weather.Rain + 1.35f * weather.Storm) * (0.86f + 0.14f * Mathf.Sin(t * 0.31f) + 0.1f * Mathf.Sin(t * 0.83f + 1f));
            _gust = Mathf.MoveTowards(_gust, blow, Time.deltaTime * 0.4f);
            Shader.SetGlobalFloat(GustId, _gust);

            // One step in a frame while somebody plays; behind a loading page as many as fit.
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            while (FinishOne(eye.ToWorld()) && Awaited && (System.Diagnostics.Stopwatch.GetTimestamp() - began) * Tick < 8.0) { }
            FinishFloors();
            _scan -= Time.unscaledDeltaTime;
            if (_scan <= 0f)
            {
                _scan = Awaited ? 0.05f : 0.5f;
                Scan(eye.ToWorld());
            }
            WatchFelled();
            WatchBodies();
            Gather(view, eye, zoom);
            DrawFalling(eye, zoom);
            _worst = System.Math.Max(_worst, (System.Diagnostics.Stopwatch.GetTimestamp() - began) * Tick);
        }

        // ---------------------------------------------------------------- drawing

        private void Gather(Camera view, Vector3 eye, float zoom)
        {
            for (int i = 0; i < Levels; i++) Drawn[i] = 0;
            ShadowsOnly = 0;
            Draws = 0;
            FloorDrawn = 0;
            GeometryUtility.CalculateFrustumPlanes(view, _planes);
            // Trees behind the eye still throw their shadow into the picture.
            Light sun = RenderSettings.sun;
            bool shadows = sun != null && sun.isActiveAndEnabled && sun.shadows != LightShadows.None && sun.intensity > 0.01f;
            Vector3 way = shadows ? sun.transform.forward : Vector3.down;
            float reach = Mathf.Max(_limits[2], _workGone) / zoom + 10f;
            foreach (Tile tile in _near)
            {
                Walk(tile, tile.Grove, reach, eye, zoom, shadows, way);
                if (tile.Floor != null) Walk(tile, tile.Floor, _floorGone / zoom + 2f, eye, zoom, false, way);
            }
            // In the beam of a torch held low, grass and ferns would leave nothing of the ground behind them.
            _byTorch = _gc.CarriedLight != null && _gc.CarriedLight.Beam;
            foreach (int key in _used) Draw(key);
            _used.Clear();
        }

        private void Walk(Tile tile, Grove g, float reach, Vector3 eye, float zoom, bool shadows, Vector3 way)
        {
            Vector3 origin = Conversions.Origin;
            for (int c = 0; c < Cells * Cells; c++)
            {
                int from = g.First[c], to = g.First[c + 1];
                if (from == to) continue;
                float x0 = tile.X * WorldLayout.ChunkSize + c % Cells * CellSize - origin.x, z0 = tile.Z * WorldLayout.ChunkSize + c / Cells * CellSize - origin.z;
                float ox = Mathf.Max(0f, Mathf.Max(x0 - eye.x, eye.x - x0 - CellSize)), oz = Mathf.Max(0f, Mathf.Max(z0 - eye.z, eye.z - z0 - CellSize)), oy = Mathf.Max(0f, Mathf.Max(g.Low[c] - eye.y, eye.y - g.High[c]));
                if (ox * ox + oz * oz + oy * oy > reach * reach) continue;
                var middle = new Vector3(x0 + CellSize * 0.5f, (g.Low[c] + g.High[c]) * 0.5f + 7f, z0 + CellSize * 0.5f);
                float wide = 49f + (g.High[c] - g.Low[c]) * 0.5f;
                bool seen = Seen(middle, wide);
                Vector3 shade = way * Mathf.Min(45f, 14f / Mathf.Max(0.05f, -way.y));
                if (!seen && !(shadows && ox * ox + oz * oz < (_shadowReach + 30f) * (_shadowReach + 30f) && Seen(middle + shade, wide + 20f))) continue;
                for (int i = from; i < to; i++) Consider(ref g.Stands[i], origin, eye, zoom, shadows, way);
            }
        }

        private void Consider(ref Stand s, Vector3 origin, Vector3 eye, float zoom, bool shadows, Vector3 way)
        {
            if (s.Gone) return;
            float x = s.X - origin.x, z = s.Z - origin.z, dx = x - eye.x, dy = s.Y - eye.y, dz = z - eye.z, away = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            float near = away * zoom;
            bool tree = s.Model < WoodsKit.Trees, floor = s.Model >= WoodsKit.Floor;
            float gone = floor ? _floorGone : tree ? _limits[2] : s.Plant < 0 || IsSolid(s.Model) ? _workGone : _shrubsGone;
            bool followed = s.Frame == _frame - 1;
            if (near >= gone && !(followed && (s.Level != None || _now - s.Turned < Change))) return;
            var middle = new Vector3(x, s.Y + s.Height * 0.5f, z);
            float radius = s.Height * 0.5f + s.Reach * 0.7f;
            if (Seen(middle, radius))
            {
                // What comes into the picture has its level at once, what is in it already changes in front of everybody's eyes.
                byte level = LevelAt(near, tree, gone, followed ? s.Level : (byte)0);
                if (!followed)
                {
                    s.Level = level;
                    s.Turned = float.NegativeInfinity;
                }
                else if (level != s.Level)
                {
                    // Turned back half-way it goes back from there.
                    float since = _now - s.Turned;
                    s.Turned = since < Change && level == s.From ? _now - (Change - since) : _now;
                    s.From = s.Level;
                    s.Level = level;
                }
                s.Frame = _frame;
                float share = (_now - s.Turned) / Change;
                if (share >= 1f)
                {
                    if (level != None) Put(ref s, x, z, level, Whole);
                    return;
                }
                int step = Mathf.Clamp((int)(share * Steps), 0, Steps - 1);
                if (level != None) Put(ref s, x, z, level, Coming + step);
                if (s.From != None) Put(ref s, x, z, s.From, Going + step);
                return;
            }
            // Out of the picture, but its shadow may not be. A coarser tree throws much the same one.
            if (!shadows || away > _shadowReach) return;
            Vector3 shade = way * Mathf.Min(45f, s.Height * 0.6f / Mathf.Max(0.05f, -way.y));
            if (!Seen(middle + shade * 0.5f, radius) && !Seen(middle + shade, radius)) return;
            Put(ref s, x, z, tree ? near < _limits[1] ? 1 : 2 : 1, Shade);
        }

        /// <summary>The level for a distance. One that is already coarser has to come a little nearer again: nobody can stand on the line and see it change back and forth.</summary>
        private byte LevelAt(float near, bool tree, float gone, byte had)
        {
            if (near >= (had == None ? gone * 0.95f : gone)) return None;
            int last = tree ? Levels - 1 : TreeForge.ShrubLevels - 1;
            for (int l = 0; l < last; l++)
                if (near < (had > l ? _limits[l] * 0.93f : _limits[l])) return (byte)l;
            return (byte)last;
        }

        private void Put(ref Stand s, float x, float z, int level, int way)
        {
            int key = (s.Model * Levels + level) * Ways + way;
            Batch b = _batches[key] ??= new Batch();
            var low = new Vector3(x - s.Reach, s.Y, z - s.Reach);
            var high = new Vector3(x + s.Reach, s.Y + s.Height, z + s.Reach);
            if (b.Count == 0)
            {
                _used.Add(key);
                b.Low = low;
                b.High = high;
            }
            else
            {
                b.Low = Vector3.Min(b.Low, low);
                b.High = Vector3.Max(b.High, high);
            }
            if (b.Count == b.Poses.Length) System.Array.Resize(ref b.Poses, Mathf.Min(MostInBatch, b.Count * 2));
            ref Matrix4x4 m = ref b.Poses[b.Count++];
            m.m00 = s.Cos;
            m.m02 = s.Sin;
            m.m20 = -s.Sin;
            m.m22 = s.Cos;
            m.m11 = s.Tall;
            m.m03 = x;
            m.m13 = s.Y;
            m.m23 = z;
            m.m33 = 1f;
            // Sheared, not turned: what grows on a slope still grows upwards.
            m.m10 = 0.01f * (s.LeanX * s.Cos - s.LeanZ * s.Sin);
            m.m12 = 0.01f * (s.LeanX * s.Sin + s.LeanZ * s.Cos);
            if (s.Model >= WoodsKit.Floor) FloorDrawn++;
            else if (way == Shade) ShadowsOnly++;
            else Drawn[level]++;
            if (b.Count < MostInBatch) return;
            Draw(key);
            _used.Remove(key);
        }

        private void Draw(int key)
        {
            Batch b = _batches[key];
            if (b.Count == 0) return;
            int model = key / Ways / Levels, level = key / Ways % Levels, way = key % Ways;
            WoodsKit.Look look = WoodsKit.Get(model, level);
            var bounds = new Bounds();
            bounds.SetMinMax(b.Low, b.High);
            var rp = new RenderParams(WoodsKit.Bark)
            {
                layer = Layers.Prop, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off, worldBounds = bounds,
                shadowCastingMode = way == Shade ? ShadowCastingMode.ShadowsOnly : ThrowsShadow(way) && (model < WoodsKit.Floor || level == 0 && _quality > 0 && !_byTorch) ? ShadowCastingMode.On : ShadowCastingMode.Off, matProps = _fades[way]
            };
            if (look.Wood)
            {
                Graphics.RenderMeshInstanced(rp, look.Mesh, 0, b.Poses, b.Count);
                Draws++;
            }
            if (look.Leaves)
            {
                rp.material = WoodsKit.Crown;
                Graphics.RenderMeshInstanced(rp, look.Mesh, 1, b.Poses, b.Count);
                Draws++;
            }
            b.Count = 0;
        }

        /// <summary>While two levels of a tree share its place, the one that covers more of it throws the shadow of both.</summary>
        private static bool ThrowsShadow(int way) => way < Coming || (way < Going ? way - Coming >= Steps / 2 : way - Going < Steps / 2);

        private bool Seen(Vector3 p, float radius)
        {
            for (int i = 0; i < 5; i++) // the far plane lies beyond the reach
            {
                Vector3 n = _planes[i].normal;
                if (n.x * p.x + n.y * p.y + n.z * p.z + _planes[i].distance < -radius) return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- tiles

        private int Across => _layout.IsChunked ? _layout.ChunksAcross : Mathf.CeilToInt(_layout.Size / WorldLayout.ChunkSize - 0.001f);

        private void Scan(Vector3 f)
        {
            const float size = WorldLayout.ChunkSize;
            bool held = Time.unscaledTime < _aheadUntil, settled = true;
            _wanted.Clear();
            Want(f, ref settled);
            if (held) Want(_ahead, ref settled);
            Settled = settled;
            // The nearest first, wherever they lie: nobody should see the wood on the horizon before the one round him.
            _wanted.Sort((a, b) => a.Away.CompareTo(b.Away));
            int busy = 0, most = Awaited ? Mathf.Clamp(System.Environment.ProcessorCount - 2, 3, 8) : 3;
            foreach (Tile t in _tiles.Values)
                if (t.Pending != null) busy++;
            foreach ((float _, int x, int z) in _wanted)
            {
                if (busy >= most) break;
                long key = ChunkContent.ChunkKey(x, z);
                if (_tiles.ContainsKey(key)) continue;
                ChunkContent chunk = _layout.IsChunked ? _layout.GetChunk(x, z) : null;
                int tx = x, tz = z;
                _tiles[key] = new Tile { X = x, Z = z, Pending = _gc.PrepareScenery(() => Plant(chunk, tx, tz)) };
                busy++;
            }

            _near.Clear();
            _drop.Clear();
            int visible = 0;
            foreach (KeyValuePair<long, Tile> kv in _tiles)
            {
                Tile tile = kv.Value;
                float away = TileDistance(f, tile.X, tile.Z);
                if (away > Drop && !(held && TileDistance(_ahead, tile.X, tile.Z) <= Drop))
                {
                    _drop.Add(kv.Key);
                    continue;
                }
                if (tile.Grove == null) continue;
                if (busy < most && WatchFloor(tile, held ? Mathf.Min(away, TileDistance(_ahead, tile.X, tile.Z)) : away)) busy++;
                if (away < 260f) _near.Add(tile);
                for (int i = 0; i < tile.Built; i++)
                {
                    Renderer r = tile.Far[i];
                    if (r == null) continue;
                    float ax = tile.X * size + i % Parts * PartSize, az = tile.Z * size + i / Parts * PartSize;
                    float dx = Mathf.Max(Mathf.Abs(ax - f.x), Mathf.Abs(ax + PartSize - f.x)), dz = Mathf.Max(Mathf.Abs(az - f.z), Mathf.Abs(az + PartSize - f.z)), dy = f.y - r.bounds.min.y;
                    // Not while all of its trees are near enough to be there themselves.
                    float shown = Mathf.Min(_cardsFrom, _shrubsGone * 0.85f) / Mathf.Max(1f, _zoom) - 8f;
                    bool show = dx * dx + dz * dz + dy * dy > shown * shown;
                    if (r.enabled != show) r.enabled = show;
                    if (show) visible++;
                }
            }
            VisibleCells = visible;
            foreach (long key in _drop)
            {
                if (_tiles[key].Root != null) Destroy(_tiles[key].Root);
                _tiles.Remove(key);
            }
        }

        /// <summary>Notes the tiles round a place that are not there yet though their land is. Its own tile and its neighbours are what settles it.</summary>
        private void Want(Vector3 f, ref bool settled)
        {
            int last = Across - 1;
            int x0 = Mathf.Max(0, WorldLayout.ChunkOf(f.x - Radius)), x1 = Mathf.Min(last, WorldLayout.ChunkOf(f.x + Radius));
            int z0 = Mathf.Max(0, WorldLayout.ChunkOf(f.z - Radius)), z1 = Mathf.Min(last, WorldLayout.ChunkOf(f.z + Radius));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float away = TileDistance(f, x, z);
                    if (away > Radius) continue;
                    if (_tiles.TryGetValue(ChunkContent.ChunkKey(x, z), out Tile known))
                    {
                        if (away < 200f && known.Grove == null) settled = false;
                        continue;
                    }
                    if (away < 200f) settled = false;
                    if (!_layout.IsChunked || _layout.HasChunk(x, z)) _wanted.Add((away, x, z));
                }
        }

        private static float TileDistance(Vector3 p, int x, int z)
        {
            const float size = WorldLayout.ChunkSize;
            float dx = Mathf.Max(0f, Mathf.Max(x * size - p.x, p.x - (x + 1) * size)), dz = Mathf.Max(0f, Mathf.Max(z * size - p.z, p.z - (z + 1) * size));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>One small step of what workers have made ready, the nearest tile's first, so that no frame has to take a whole tile. False if there was none.</summary>
        private bool FinishOne(Vector3 f)
        {
            bool held = Time.unscaledTime < _aheadUntil;
            Tile next = null;
            float least = float.MaxValue;
            foreach (KeyValuePair<long, Tile> kv in _tiles)
            {
                Tile t = kv.Value;
                if (t.Pending != null ? !t.Pending.IsCompleted : t.Grove == null || t.Built == Parts * Parts && t.StaleParts == 0) continue;
                float away = TileDistance(f, t.X, t.Z);
                if (held) away = Mathf.Min(away, TileDistance(_ahead, t.X, t.Z));
                if (away >= least) continue;
                least = away;
                next = t;
            }
            if (next == null) return false;
            if (next.Pending != null)
            {
                next.Grove = next.Pending.Result;
                next.Pending = null;
                _scan = 0f;
                Arrived(next);
                return true;
            }
            if (next.Built < Parts * Parts)
            {
                BuildPart(next, next.Built++);
                return true;
            }
            for (int i = 0; i < Parts * Parts; i++)
            {
                if (!next.Stale[i]) continue;
                next.Stale[i] = false;
                next.StaleParts--;
                next.Grove.Cards[i] = Cards(next.Grove, next.X, next.Z, i);
                if (next.Far[i] != null)
                {
                    Destroy(next.Far[i].GetComponent<MeshFilter>().sharedMesh);
                    Destroy(next.Far[i].gameObject);
                    next.Far[i] = null;
                }
                BuildPart(next, i);
                break;
            }
            return true;
        }

        private void BuildPart(Tile tile, int part)
        {
            if (tile.Root == null)
            {
                tile.Root = new GameObject($"Far trees {tile.X},{tile.Z}");
                tile.Root.transform.SetParent(_root, false);
                tile.Root.transform.localPosition = new Vector3(tile.X * WorldLayout.ChunkSize, 0f, tile.Z * WorldLayout.ChunkSize);
                tile.Root.AddComponent<FarMeshes>();
            }
            CardMesh c = tile.Grove.Cards[part];
            tile.Grove.Cards[part] = null;
            if (c == null) return;
            var mesh = new Mesh { name = "Far trees" };
            mesh.SetVertices(c.Feet);
            mesh.SetUVs(0, c.Corners);
            mesh.SetColors(c.Kinds);
            mesh.SetTriangles(c.Triangles, 0, false);
            mesh.bounds = c.Bounds;
            mesh.UploadMeshData(true);
            var go = new GameObject("Cell");
            go.transform.SetParent(tile.Root.transform, false);
            go.layer = Layers.Prop;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = WoodsKit.Far;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            tile.Far[part] = r;
        }

        /// <summary>Destroys the merged cards with their tile.</summary>
        private sealed class FarMeshes : MonoBehaviour
        {
            private void OnDestroy()
            {
                foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>(true))
                    if (f.sharedMesh != null) Destroy(f.sharedMesh);
            }
        }

        // ---------------------------------------------------------------- planting (worker threads)

        private Grove Plant(ChunkContent chunk, int tx, int tz)
        {
            var found = new List<Stand>();
            foreach (NodeSeed n in chunk != null ? chunk.Nodes : _layout.Nodes)
            {
                if (chunk == null && (WorldLayout.ChunkOf(n.Position.X) != tx || WorldLayout.ChunkOf(n.Position.Z) != tz)) continue;
                ResourceNodeDefinition def = _gc.Session.Content.Node(n.DefId);
                if (def == null) continue;
                if (WoodsKit.TryTree(def.Visual, out TreeKind kind)) found.Add(Make(n.Position, n.Yaw, n.Scale, ModelAt(kind, n.Position), -1));
                else if (def.Visual == "bush") found.Add(Make(n.Position, n.Yaw, n.Scale, ModelAt(ShrubKind.Berries, n.Position), -1));
            }
            Woodland.Tile between = _layout.Woods.Plants(_layout, _gc.Session.World.Seed, chunk, tx, tz);
            if (between != null)
            {
                WoodlandField field = _layout.Woods.Field(_layout, _gc.Session.World.Seed, tx, tz);
                foreach (Plant p in between.Plants)
                {
                    Stand s = Make(p.Position, p.Yaw, p.Scale, ModelOf(p), p.Slot);
                    // Inside a forest nobody sees its bushes from afar; a hedge is little else.
                    if (p.Kind >= Growth.YoungSpruce && p.Kind <= Growth.Bramble && p.Slot < Woodland.HedgeSlots && s.Height > 0.9f && field.Cover(p.X, p.Z) < 0.55f) s.Picture = (byte)(1 + PictureOf(p));
                    found.Add(s);
                }
            }
            Grove g = Sorted(found, tx, tz);
            g.Cards = new CardMesh[Parts * Parts];
            for (int i = 0; i < Parts * Parts; i++) g.Cards[i] = Cards(g, tx, tz, i);
            return g;
        }

        /// <summary>Stands in their cells, sorted by counting.</summary>
        private static Grove Sorted(List<Stand> found, int tx, int tz)
        {
            const float size = WorldLayout.ChunkSize;
            var g = new Grove { Stands = new Stand[found.Count] };
            var cells = new int[found.Count];
            for (int i = 0; i < cells.Length; i++)
            {
                int cx = Mathf.Clamp((int)((found[i].X - tx * size) / CellSize), 0, Cells - 1), cz = Mathf.Clamp((int)((found[i].Z - tz * size) / CellSize), 0, Cells - 1);
                cells[i] = cz * Cells + cx;
                g.First[cells[i] + 1]++;
            }
            for (int c = 0; c < Cells * Cells; c++)
            {
                g.First[c + 1] += g.First[c];
                g.Low[c] = float.MaxValue;
                g.High[c] = float.MinValue;
            }
            var next = (int[])g.First.Clone();
            for (int i = 0; i < cells.Length; i++)
            {
                int c = cells[i];
                g.Stands[next[c]++] = found[i];
                g.Low[c] = Mathf.Min(g.Low[c], found[i].Y);
                g.High[c] = Mathf.Max(g.High[c], found[i].Y);
            }
            return g;
        }

        /// <summary>Which of its shapes a tree has. The same place always holds the same tree.</summary>
        internal static int ModelAt(TreeKind kind, Vec3 p) =>
            WoodsKit.ModelOf(kind, Mathf.FloorToInt(Noise.Hash01(8311, Mathf.RoundToInt(p.X * 16f), Mathf.RoundToInt(p.Z * 16f)) * 12f));

        /// <summary>The same for a plant of the woodland and for the node it becomes: by its kind and its place.</summary>
        private static int ModelOf(in Plant p)
        {
            switch (p.Kind)
            {
                case Growth.Spruce: return ModelAt(TreeKind.Spruce, p.Position);
                case Growth.Pine: return ModelAt(TreeKind.Pine, p.Position);
                case Growth.Birch: return ModelAt(TreeKind.Birch, p.Position);
                case Growth.Oak: return ModelAt(TreeKind.Oak, p.Position);
                case Growth.DeadTree: return ModelAt(TreeKind.Dead, p.Position);
                case Growth.Log: return ModelAt(ShrubKind.Log, p.Position);
                case Growth.Boulder: return ModelAt(ShrubKind.Boulder, p.Position);
                case Growth.YoungSpruce: return ModelAt(ShrubKind.YoungSpruce, p.Position);
                case Growth.YoungBirch: return ModelAt(ShrubKind.YoungBirch, p.Position);
                case Growth.Hazel: return ModelAt(ShrubKind.Hazel, p.Position);
                case Growth.Bramble: return ModelAt(ShrubKind.Bramble, p.Position);
                case Growth.Fern: return ModelAt(ShrubKind.Ferns, p.Position);
                case Growth.Heath: return ModelAt(ShrubKind.Heath, p.Position);
                case Growth.Grass: return ModelAt(ShrubKind.Grasses, p.Position);
                case Growth.Stones: return ModelAt(ShrubKind.Stones, p.Position);
                default: return ModelAt(ShrubKind.Stump, p.Position);
            }
        }

        /// <summary>The tree whose picture stands for a bush: a young one is like the grown one, the others are like an oak's crown.</summary>
        private static int PictureOf(in Plant p) => ModelAt(p.Kind == Growth.YoungSpruce ? TreeKind.Spruce : p.Kind == Growth.YoungBirch ? TreeKind.Birch : TreeKind.Oak, p.Position);

        internal static int ModelAt(ShrubKind kind, Vec3 p) =>
            WoodsKit.ModelOf(kind, Mathf.FloorToInt(Noise.Hash01(8313, Mathf.RoundToInt(p.X * 16f), Mathf.RoundToInt(p.Z * 16f)) * TreeForge.ShrubVariants));

        private static Stand Make(Vec3 p, float yaw, float scale, int model, int plant)
        {
            float a = yaw * Mathf.Deg2Rad;
            return new Stand
            {
                X = p.X, Y = p.Y, Z = p.Z, Cos = Mathf.Cos(a) * scale, Sin = Mathf.Sin(a) * scale, Tall = scale, Height = WoodsKit.Heights[model] * scale, Reach = WoodsKit.Reaches[model] * scale,
                Model = (short)model, Turn = (byte)(Mathf.RoundToInt(Mathf.Repeat(yaw / 360f, 1f) * 256f) & 255), Plant = plant
            };
        }

        /// <summary>The cards for one 128 m part of a tile, relative to the tile's corner.</summary>
        private static CardMesh Cards(Grove g, int tx, int tz, int part)
        {
            int count = 0, px = part % Parts * 2, pz = part / Parts * 2;
            for (int k = 0; k < 4; k++)
            {
                int c = (pz + (k >> 1)) * Cells + px + (k & 1);
                for (int i = g.First[c]; i < g.First[c + 1]; i++)
                    if (!g.Stands[i].Gone && (g.Stands[i].Model < WoodsKit.Trees || g.Stands[i].Picture > 0)) count++;
            }
            if (count == 0) return null;
            count = Mathf.Min(count, 16000);
            var m = new CardMesh { Feet = new Vector3[count * 4], Corners = new Vector4[count * 4], Kinds = new Color32[count * 4], Triangles = new ushort[count * 6] };
            Vector3 low = Vector3.one * float.MaxValue, high = Vector3.one * float.MinValue;
            int n = 0;
            for (int k = 0; k < 4; k++)
            {
                int c = (pz + (k >> 1)) * Cells + px + (k & 1);
                for (int i = g.First[c]; i < g.First[c + 1] && n < count; i++)
                {
                    ref Stand s = ref g.Stands[i];
                    bool bush = s.Model >= WoodsKit.Trees;
                    if (s.Gone || bush && s.Picture == 0) continue;
                    float size = Mathf.Sqrt(s.Cos * s.Cos + s.Sin * s.Sin), half = bush ? s.Reach : WoodsKit.CardHalf[s.Model] * size, tall = bush ? s.Height : WoodsKit.CardHeight[s.Model] * s.Tall;
                    var foot = new Vector3(s.X - tx * WorldLayout.ChunkSize, s.Y, s.Z - tz * WorldLayout.ChunkSize);
                    bool crown = bush && s.Picture > WoodsKit.ModelOf(TreeKind.Oak, 0) && s.Picture <= WoodsKit.ModelOf(TreeKind.Oak, 0) + TreeForge.Variants(TreeKind.Oak);
                    var kind = new Color32(bush ? (byte)(s.Picture - 1) : (byte)s.Model, s.Turn, crown ? CrownFrom : (byte)0, bush ? (byte)0 : (byte)255);
                    for (int j = 0; j < 4; j++)
                    {
                        m.Feet[n * 4 + j] = foot;
                        m.Corners[n * 4 + j] = new Vector4((j & 1) == 0 ? -1f : 1f, j < 2 ? 0f : 1f, half, tall);
                        m.Kinds[n * 4 + j] = kind;
                    }
                    int v = n * 4, t = n * 6;
                    m.Triangles[t] = (ushort)v;
                    m.Triangles[t + 1] = (ushort)(v + 2);
                    m.Triangles[t + 2] = (ushort)(v + 1);
                    m.Triangles[t + 3] = (ushort)(v + 1);
                    m.Triangles[t + 4] = (ushort)(v + 2);
                    m.Triangles[t + 5] = (ushort)(v + 3);
                    low = Vector3.Min(low, foot - new Vector3(half, 0.5f, half));
                    high = Vector3.Max(high, foot + new Vector3(half, tall + 0.5f, half));
                    n++;
                }
            }
            m.Bounds = new Bounds((low + high) * 0.5f, high - low);
            return m;
        }
    }
}
