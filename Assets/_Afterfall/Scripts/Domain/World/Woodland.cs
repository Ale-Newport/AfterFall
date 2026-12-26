using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>What grows or lies between the resource nodes of the countryside.</summary>
    public enum Growth : byte { Spruce, Pine, Birch, Oak, DeadTree, Log, Boulder, YoungSpruce, YoungBirch, Hazel, Bramble, Stump, Fern, Heath, Grass, Stones }

    /// <summary>One plant (or trunk, or boulder) of a tile: its place, turn, size and the slot that names it.</summary>
    public struct Plant
    {
        public float X, Y, Z, Yaw, Scale;
        public int Slot;
        public Growth Kind;

        public Vec3 Position => new Vec3(X, Y, Z);

        /// <summary>The resource node it is once somebody works on it; null for what cannot be worked (young trees, bushes).</summary>
        public string NodeId => NodeOf(Kind);

        public static string NodeOf(Growth kind)
        {
            switch (kind)
            {
                case Growth.Spruce: return "tree_spruce";
                case Growth.Pine: return "tree_pine";
                case Growth.Birch: return "tree_birch";
                case Growth.Oak: return "tree_oak";
                case Growth.DeadTree: return "tree_dead";
                case Growth.Log: return "log_fallen";
                case Growth.Boulder: return "boulder_mossy";
                case Growth.Stump: return "stump_old";
                default: return null;
            }
        }
    }

    /// <summary>A round piece of ground on which nothing of the woodland stands.</summary>
    public struct WoodlandClearing
    {
        public float X, Z, Radius;
    }

    /// <summary>
    /// Where the woodland is on one tile, on a 4 m lattice: how thick it stands and where its trails run. The planting and
    /// the painting of the ground both read it, so the forest floor lies under the trees. Depends on the seed and the place only.
    /// </summary>
    public sealed class WoodlandField
    {
        public const int Step = 4, Cells = (int)WorldLayout.ChunkSize / Step;
        public const float NoTrail = 99f;
        private const int Side = Cells + 1;

        private readonly float[] _cover = new float[Side * Side], _trail = new float[Side * Side], _lost = new float[Side * Side];
        public float MinX { get; }
        public float MinZ { get; }

        /// <summary>Whether there is any woodland on the tile.</summary>
        public bool Any { get; }

        public WoodlandField(WorldLayout layout, int seed, float minX, float minZ)
        {
            MinX = minX;
            MinZ = minZ;
            // How strong the forest is, on 8 m; its edge is then made ragged on 4 m.
            const int half = Cells / 2 + 1;
            var strength = new float[half * half];
            for (int z = 0; z < half; z++)
                for (int x = 0; x < half; x++) strength[z * half + x] = Strength(layout, seed, minX + x * 8f, minZ + z * 8f);
            for (int z = 0; z < Side; z++)
                for (int x = 0; x < Side; x++)
                {
                    int i = Math.Min(x / 2, half - 2), j = Math.Min(z / 2, half - 2), k = j * half + i;
                    float tx = (x - i * 2) * 0.5f, tz = (z - j * 2) * 0.5f;
                    float a = strength[k] + (strength[k + 1] - strength[k]) * tx, b = strength[k + half] + (strength[k + half + 1] - strength[k + half]) * tx;
                    float s = a + (b - a) * tz, wx = minX + x * Step, wz = minZ + z * Step;
                    if (s > 0.01f && s < 0.99f) s += Noise.Fbm(seed + 831, wx * 0.045f, wz * 0.045f, 3) * 1.5f * Math.Min(1f, 4f * s * (1f - s)) * 0.45f;
                    s = Smooth(0.28f, 0.72f, s);
                    // Glades lie open in it, with bushes round them like any other edge.
                    if (s > 0.02f) s *= 1f - 0.97f * Smooth(0.24f, 0.4f, Noise.Fbm(seed + 823, wx * 0.017f, wz * 0.017f, 2));
                    _cover[z * Side + x] = s;
                    if (s > 0.02f) Any = true;
                }
            if (Any) Trails(seed);
        }

        /// <summary>Trails wind where a slow noise passes zero: long bends that never cross and never end at a wall.</summary>
        private void Trails(int seed)
        {
            var v = new float[(Side + 2) * (Side + 2)];
            for (int z = 0; z < Side + 2; z++)
                for (int x = 0; x < Side + 2; x++) v[z * (Side + 2) + x] = Noise.Fbm(seed + 841, (MinX + (x - 1) * Step) * 0.0052f, (MinZ + (z - 1) * Step) * 0.0052f, 2);
            for (int z = 0; z < Side; z++)
                for (int x = 0; x < Side; x++)
                {
                    int k = (z + 1) * (Side + 2) + x + 1, at = z * Side + x;
                    float dx = (v[k + 1] - v[k - 1]) / (2f * Step), dz = (v[k + Side + 2] - v[k - Side - 2]) / (2f * Step), grade = (float)Math.Sqrt(dx * dx + dz * dz);
                    float away = v[k] / Math.Max(grade, 0.0006f);
                    // In the open and in some stretches of the forest there is none.
                    _lost[at] = 8f * Math.Min(1f, Smooth(0.3f, 0.05f, _cover[at]) + Smooth(-0.25f, -0.5f, Noise.Value(seed + 842, (MinX + x * Step) * 0.0037f, (MinZ + z * Step) * 0.0037f)));
                    _trail[at] = Math.Max(-40f, Math.Min(40f, away));
                }
        }

        /// <summary>0 in the open, 1 in closed forest.</summary>
        public float Cover(float x, float z) => At(_cover, x, z);

        /// <summary>Metres to the middle of the nearest trail (roughly; large where there is none).</summary>
        public float Trail(float x, float z) => Any ? Math.Abs(At(_trail, x, z)) + At(_lost, x, z) : NoTrail;

        private float At(float[] field, float x, float z)
        {
            float u = Math.Max(0f, Math.Min(Cells, (x - MinX) / Step)), v = Math.Max(0f, Math.Min(Cells, (z - MinZ) / Step));
            int i = Math.Min((int)u, Cells - 1), j = Math.Min((int)v, Cells - 1), k = j * Side + i;
            u -= i;
            v -= j;
            float a = field[k] + (field[k + 1] - field[k]) * u, b = field[k + Side] + (field[k + Side + 1] - field[k + Side]) * u;
            return a + (b - a) * v;
        }

        /// <summary>How much of a forest the generator puts at a place: the rule its own trees follow, without a hard edge.</summary>
        private static float Strength(WorldLayout layout, int seed, float x, float z)
        {
            if (layout.Chunks is BasinWorld basin) return basin.WoodStrength(x, z);
            if (layout.Version >= 2) return Smooth(-0.14f, 0.2f, WorldGenerator.RegionForest(seed, x, z));
            return Smooth(-0.19f, 0.15f, Noise.Fbm(seed + 77, x * 0.011f, z * 0.011f, 3) + (256f - x) / 256f * 0.25f);
        }

        internal static float Smooth(float from, float to, float v)
        {
            float t = Math.Max(0f, Math.Min(1f, (v - from) / (to - from)));
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>The fields of the farmland: a slightly bent grid whose lines are hedged.</summary>
    public static class FieldPattern
    {
        public const float Wide = 260f, Deep = 210f;

        /// <summary>Metres to the nearest field boundary, which field it is, and the place along the two lines.</summary>
        public static float Edge(float x, float z, out int column, out int row, out float wx, out float wz)
        {
            wx = x + Noise.Fbm(401, x * 0.004f, z * 0.004f, 2) * 40f;
            wz = z + Noise.Fbm(402, x * 0.004f, z * 0.004f, 2) * 40f;
            column = (int)Math.Floor(wx / Wide);
            row = (int)Math.Floor(wz / Deep);
            float a = wx - column * Wide, b = wz - row * Deep;
            return Math.Min(Math.Min(a, Wide - a), Math.Min(b, Deep - b));
        }
    }

    /// <summary>
    /// The woodland between the resource nodes: trees, young growth, bushes, fallen trunks, stumps and boulders, planted per
    /// 512 m tile from the seed and the place alone, after everything the generator has put there, which none of it moves.
    /// It is scenery until somebody works on it: then the tree becomes a resource node (<see cref="WoodlandRules"/>).
    /// Tiles are kept in a small cache; planting is safe on worker threads.
    /// </summary>
    public sealed class Woodland
    {
        /// <summary>One tile's plants, in order of their cells of 64 m.</summary>
        public sealed class Tile
        {
            public const int Side = 8;
            public int X, Z;
            public Plant[] Plants;
            public readonly int[] First = new int[Side * Side + 1];

            /// <summary>The plants around a place, into a list that is cleared first (their indices in <see cref="Plants"/>).</summary>
            public void Near(float x, float z, float radius, List<int> into)
            {
                into.Clear();
                const float cell = WorldLayout.ChunkSize / Side;
                float lx = x - X * WorldLayout.ChunkSize, lz = z - Z * WorldLayout.ChunkSize;
                int x0 = Math.Max(0, (int)Math.Floor((lx - radius) / cell)), x1 = Math.Min(Side - 1, (int)Math.Floor((lx + radius) / cell));
                int z0 = Math.Max(0, (int)Math.Floor((lz - radius) / cell)), z1 = Math.Min(Side - 1, (int)Math.Floor((lz + radius) / cell));
                for (int cz = z0; cz <= z1; cz++)
                    for (int cx = x0; cx <= x1; cx++)
                        for (int i = First[cz * Side + cx]; i < First[cz * Side + cx + 1]; i++)
                        {
                            float dx = Plants[i].X - x, dz = Plants[i].Z - z;
                            if (dx * dx + dz * dz <= radius * radius) into.Add(i);
                        }
            }
        }

        // As many as are drawn around a survivor: working on a tree must not plant its tile again.
        private const int Kept = 40;
        /// <summary>Metres between the places where a tree may stand, a bush may stand, and something heavy may lie.</summary>
        public const float TreeGrid = 512f / 104f, BushGrid = 512f / 150f, HeavyGrid = 16f;
        /// <summary>Metres between the bushes that close a hedge, and between the patches that cover the forest floor.</summary>
        public const float HedgeGrid = 2f, FloorGrid = 512f / 160f;
        /// <summary>The first slot of the bushes that close a hedge: they are only seen from near.</summary>
        public const int HedgeSlots = 300000;
        private const int Trees = 104, Bushes = 150, Heavies = 32, Hedges = 256, Floors = 160, BushSlots = 100000, HeavySlots = 200000, FloorSlots = 400000;

        private readonly object _lock = new object();
        private readonly Dictionary<long, Tile> _tiles = new Dictionary<long, Tile>();
        private readonly Dictionary<long, WoodlandField> _fields = new Dictionary<long, WoodlandField>();
        private readonly LinkedList<long> _tileOrder = new LinkedList<long>(), _fieldOrder = new LinkedList<long>();

        /// <summary>
        /// Ground that stays open in this world: what a survivor had built before there was a forest around it.
        /// Set once, before the first tile is planted.
        /// </summary>
        public IReadOnlyList<WoodlandClearing> Clearings { get; private set; } = Array.Empty<WoodlandClearing>();

        public void Clear(IReadOnlyList<WoodlandClearing> clearings)
        {
            lock (_lock)
            {
                Clearings = clearings ?? Array.Empty<WoodlandClearing>();
                _tiles.Clear();
                _tileOrder.Clear();
            }
        }

        /// <summary>Where the woodland is on a tile.</summary>
        public WoodlandField Field(WorldLayout layout, int seed, int tx, int tz)
        {
            long key = ChunkContent.ChunkKey(tx, tz);
            if (Recall(_fields, _fieldOrder, key, out WoodlandField f)) return f;
            return Remember(_fields, _fieldOrder, key, new WoodlandField(layout, seed, tx * WorldLayout.ChunkSize, tz * WorldLayout.ChunkSize));
        }

        /// <summary>
        /// The plants of a tile, planted now if they are not at hand. In a chunked world the chunk's content must exist
        /// (<paramref name="chunk"/>); without it the answer is null.
        /// </summary>
        public Tile Plants(WorldLayout layout, int seed, ChunkContent chunk, int tx, int tz)
        {
            if (layout.IsChunked && chunk == null) return null;
            long key = ChunkContent.ChunkKey(tx, tz);
            if (Recall(_tiles, _tileOrder, key, out Tile t)) return t;
            return Remember(_tiles, _tileOrder, key, Grow(layout, seed, chunk, tx, tz));
        }

        private bool Recall<T>(Dictionary<long, T> from, LinkedList<long> order, long key, out T value)
        {
            lock (_lock)
            {
                if (!from.TryGetValue(key, out value)) return false;
                if (order.First.Value != key)
                {
                    order.Remove(key);
                    order.AddFirst(key);
                }
                return true;
            }
        }

        private T Remember<T>(Dictionary<long, T> into, LinkedList<long> order, long key, T value)
        {
            lock (_lock)
            {
                if (into.TryGetValue(key, out T first)) return first;
                into[key] = value;
                order.AddFirst(key);
                if (order.Count > Kept)
                {
                    into.Remove(order.Last.Value);
                    order.RemoveLast();
                }
                return value;
            }
        }

        // ------------------------------------------------------------------ planting

        private Tile Grow(WorldLayout layout, int seed, ChunkContent chunk, int tx, int tz)
        {
            float x0 = tx * WorldLayout.ChunkSize, z0 = tz * WorldLayout.ChunkSize;
            WoodlandField field = Field(layout, seed, tx, tz);
            var tile = new Tile { X = tx, Z = tz };
            var basin = layout.Chunks as BasinWorld;
            bool farms = basin != null && basin.HasFarms(x0, z0);
            if (!field.Any && !farms)
            {
                tile.Plants = Array.Empty<Plant>();
                return tile;
            }
            var ground = new WoodlandGround(x0, z0);
            Block(layout, chunk, tx, tz, ground);
            foreach (WoodlandClearing c in Clearings) ground.Disc(c.X, c.Z, c.Radius, c.Radius);

            var plants = new List<Plant>(field.Any ? 8000 : 600);
            var rng = DeterministicRandom.Derive(seed, $"woodland:{tx}:{tz}");
            bool Stand(float x, float z, Growth kind, float yaw, float scale, int slot, float steepest) => Put(layout, plants, x, z, kind, yaw, scale, slot, steepest);

            // Every place draws the same count of numbers whatever becomes of it, so one thing never moves another.
            // Something heavy first: the trees keep clear of it.
            for (int k = 0; k < Heavies * Heavies; k++)
            {
                float x = x0 + (k % Heavies + 0.1f + 0.8f * rng.NextFloat()) * HeavyGrid, z = z0 + (k / Heavies + 0.1f + 0.8f * rng.NextFloat()) * HeavyGrid;
                float roll = rng.NextFloat(), yaw = rng.Range(0f, 360f), size = rng.NextFloat();
                float cover = field.Cover(x, z);
                if (cover < 0.3f || ground.At(x, z) != 0 || field.Trail(x, z) < 3f) continue;
                float slope = layout.Height.SlopeDegrees(x, z), stones = 0.09f + 0.14f * WoodlandField.Smooth(10f, 26f, slope) + 0.1f * WoodlandField.Smooth(0.15f, 0.5f, Noise.Value(seed + 851, x * 0.02f, z * 0.02f));
                if (roll < stones)
                {
                    if (Stand(x, z, Growth.Boulder, yaw, 0.6f + size * size * 1.1f, HeavySlots + k, 40f)) ground.Disc(x, z, 1.4f, 2.6f);
                }
                else if (roll < stones + 0.21f)
                {
                    // A trunk rests along the slope, not down it: it is long, and its ends would hang in the air.
                    float gx = layout.HeightAt(x + 2f, z) - layout.HeightAt(x - 2f, z), gz = layout.HeightAt(x, z + 2f) - layout.HeightAt(x, z - 2f);
                    if (slope > 2f) yaw = (float)(Math.Atan2(gx, gz) * 180.0 / Math.PI) + (yaw - 180f) * Math.Min(0.1f, 0.3f / slope);
                    float length = 0.75f + size * 0.35f;
                    if (slope < 20f && Stand(x, z, Growth.Log, yaw, length, HeavySlots + k, 20f)) ground.Box(x, z, 3.3f * length, 0f, yaw, 1f, 1.8f);
                }
                else if (roll < stones + 0.35f && Stand(x, z, Growth.Stump, yaw, 0.8f + size * 0.5f, HeavySlots + k, 32f)) ground.Disc(x, z, 0.9f, 1.7f);
            }

            for (int k = 0; k < Trees * Trees; k++)
            {
                float x = x0 + (k % Trees + 0.24f + 0.52f * rng.NextFloat()) * TreeGrid, z = z0 + (k / Trees + 0.24f + 0.52f * rng.NextFloat()) * TreeGrid;
                float roll = rng.NextFloat(), kindRoll = rng.NextFloat(), yaw = rng.Range(0f, 360f), size = rng.NextFloat();
                float cover = field.Cover(x, z);
                float hedge = cover < 0.3f && farms ? basin.Hedge(x, z) : 0f;
                if (cover < 0.05f && hedge < 0.5f) continue;
                if (ground.At(x, z) != 0) continue;
                if (hedge >= 0.5f && cover < 0.3f)
                {
                    // Trees kept low by the hedging, and here and there one that was left to grow.
                    if (roll < 0.5f) Stand(x, z, kindRoll < 0.78f ? Growth.Oak : Growth.Birch, yaw, roll < 0.09f ? 0.7f + 0.45f * size : 0.34f + 0.36f * size * size, k, 28f);
                    continue;
                }
                float chance = 0.74f * WoodlandField.Smooth(0.02f, 0.75f, cover);
                if (roll > chance || field.Trail(x, z) < 2.1f) continue;
                float high = layout.HeightAt(x, z);
                Growth kind = Species(seed, x, z, high, cover, kindRoll, basin);
                // Whole groves are young; towards the edge and high up the trees stay lower.
                float age = 0.92f + 0.24f * Noise.Fbm(seed + 829, x * 0.012f, z * 0.012f, 2);
                float scale = age * (0.8f + 0.42f * size) * (0.72f + 0.28f * WoodlandField.Smooth(0.1f, 0.7f, cover)) * (1f - 0.35f * WoodlandField.Smooth(380f, 560f, high));
                Stand(x, z, kind, yaw, Math.Max(0.5f, Math.Min(1.32f, scale)), k, 38f);
            }

            for (int k = 0; k < Bushes * Bushes; k++)
            {
                float x = x0 + (k % Bushes + 0.15f + 0.7f * rng.NextFloat()) * BushGrid, z = z0 + (k / Bushes + 0.15f + 0.7f * rng.NextFloat()) * BushGrid;
                float roll = rng.NextFloat(), kindRoll = rng.NextFloat(), yaw = rng.Range(0f, 360f), size = rng.NextFloat();
                float cover = field.Cover(x, z);
                float hedge = cover < 0.3f && farms ? basin.Hedge(x, z) : 0f;
                if (cover < 0.03f && hedge < 0.2f) continue;
                if (ground.At(x, z) == 2) continue;
                if (hedge >= 0.2f && cover < 0.3f)
                {
                    Growth hedged = kindRoll < 0.68f ? Growth.Hazel : kindRoll < 0.96f ? Growth.Bramble : Growth.YoungBirch;
                    if (roll < 0.97f * hedge) Stand(x, z, hedged, yaw, BushSize(hedged, true, size), BushSlots + k, 30f);
                    continue;
                }
                if (field.Trail(x, z) < 1.5f) continue;
                // The edge is thick with bushes; inside they stand in patches, and so do the young spruces.
                float edge = WoodlandField.Smooth(0.03f, 0.3f, cover) * WoodlandField.Smooth(0.95f, 0.55f, cover);
                float patch = Noise.Fbm(seed + 827, x * 0.028f, z * 0.028f, 2), spruces = WoodlandField.Smooth(0.16f, 0.4f, Noise.Fbm(seed + 828, x * 0.022f, z * 0.022f, 2));
                float chance = 0.5f * edge + 0.46f * WoodlandField.Smooth(-0.02f, 0.36f, patch) + 0.5f * spruces * cover + 0.15f;
                if (roll > chance * Math.Min(1f, cover * 5f)) continue;
                Growth kind;
                if (kindRoll < 0.75f * spruces) kind = Growth.YoungSpruce;
                else if (edge > 0.4f) kind = kindRoll < 0.86f ? size < 0.45f ? Growth.Bramble : Growth.Hazel : Growth.YoungBirch;
                else kind = kindRoll < 0.5f ? Growth.Bramble : kindRoll < 0.72f ? Growth.Hazel : kindRoll < 0.9f ? Growth.YoungSpruce : Growth.YoungBirch;
                Stand(x, z, kind, yaw, BushSize(kind, false, size), BushSlots + k, 36f);
            }

            // What closes the gaps of a hedge down to the ground, last of all: nothing that stood before moves for it.
            if (farms)
            {
                rng = DeterministicRandom.Derive(seed, $"hedges:{tx}:{tz}");
                for (int k = 0; k < Hedges * Hedges; k++)
                {
                    float x = x0 + (k % Hedges + 0.2f + 0.6f * rng.NextFloat()) * HedgeGrid, z = z0 + (k / Hedges + 0.2f + 0.6f * rng.NextFloat()) * HedgeGrid;
                    float kindRoll = rng.NextFloat(), yaw = rng.Range(0f, 360f), size = rng.NextFloat();
                    // Narrower than the hedge: it makes it thick, not wide.
                    if (basin.Hedge(x, z) < 0.6f || field.Cover(x, z) >= 0.3f || ground.At(x, z) == 2) continue;
                    Growth hedged = kindRoll < 0.6f ? Growth.Bramble : Growth.Hazel;
                    Stand(x, z, hedged, yaw, hedged == Growth.Hazel ? 0.5f + 0.35f * size : 1f + 0.5f * size, HedgeSlots + k, 30f);
                }
            }

            Sort(tile, plants);
            return tile;
        }

        /// <summary>How far the long grass of a wood runs out into the open, less and less of it (m).</summary>
        private const float Fringe = 16f;

        /// <summary>The most of a forest at <paramref name="away"/> metres to the four sides of a place.</summary>
        private static float Beside(WoodlandField field, float x, float z, float away) =>
            Math.Max(Math.Max(field.Cover(x + away, z), field.Cover(x - away, z)), Math.Max(field.Cover(x, z + away), field.Cover(x, z - away)));

        /// <summary>Whether a tile has slopes that shed stones.</summary>
        private static bool Slopes(WorldLayout layout, float x0, float z0)
        {
            for (int k = 0; k < 256; k++)
                if (layout.Height.SlopeDegrees(x0 + 16f + k % 16 * 32f, z0 + 16f + k / 16 * 32f) > 18f) return true;
            return false;
        }

        private static bool Put(WorldLayout layout, List<Plant> plants, float x, float z, Growth kind, float yaw, float scale, int slot, float steepest)
        {
            float y = layout.HeightAt(x, z);
            if (y < Math.Max(layout.SeaLevel, layout.WaterLevel) + 0.9f || layout.Height.SlopeDegrees(x, z) > steepest || layout.IsWater(x + 2.5f, z) || layout.IsWater(x - 2.5f, z) || layout.IsWater(x, z + 2.5f) || layout.IsWater(x, z - 2.5f)) return false;
            plants.Add(new Plant { X = x, Y = y, Z = z, Yaw = yaw, Scale = scale, Kind = kind, Slot = slot });
            return true;
        }

        /// <summary>
        /// What covers the floor of a tile's woods between everything that <see cref="Plants"/> holds: ferns where it is damp,
        /// bilberries under the conifers, long grass where light falls in, along the hedges and some way out of the wood, and small stones, most of them on slopes.
        /// It lies at fixed places like the rest but is only there to be seen: nobody can work on it, nothing walks round it, and it is not
        /// kept here. Null as long as the tile's own content is missing.
        /// </summary>
        public Tile Undergrowth(WorldLayout layout, int seed, ChunkContent chunk, int tx, int tz)
        {
            Tile above = Plants(layout, seed, chunk, tx, tz);
            if (above == null) return null;
            float x0 = tx * WorldLayout.ChunkSize, z0 = tz * WorldLayout.ChunkSize;
            WoodlandField field = Field(layout, seed, tx, tz);
            var tile = new Tile { X = tx, Z = tz, Plants = Array.Empty<Plant>() };
            var basin = layout.Chunks as BasinWorld;
            bool farms = basin != null && basin.HasFarms(x0, z0), slopes = Slopes(layout, x0, z0);
            if (!field.Any && !farms && !slopes) return tile;
            var ground = new WoodlandGround(x0, z0);
            Block(layout, chunk, tx, tz, ground);
            foreach (WoodlandClearing c in Clearings) ground.Disc(c.X, c.Z, c.Radius, c.Radius);
            foreach (Plant p in above.Plants)
            {
                if (p.Kind == Growth.Log) ground.Box(p.X, p.Z, 2.4f * p.Scale, 0f, p.Yaw, 0.7f, 0.7f);
                else if (p.Kind == Growth.Boulder || p.Kind == Growth.Stump) ground.Disc(p.X, p.Z, p.Scale, p.Scale);
            }
            var plants = new List<Plant>(field.Any ? 12000 : 1000);
            var rng = DeterministicRandom.Derive(seed, $"undergrowth:{tx}:{tz}");
            for (int k = 0; k < Floors * Floors; k++)
            {
                float x = x0 + (k % Floors + 0.08f + 0.84f * rng.NextFloat()) * FloorGrid, z = z0 + (k / Floors + 0.08f + 0.84f * rng.NextFloat()) * FloorGrid;
                float roll = rng.NextFloat(), kindRoll = rng.NextFloat(), yaw = rng.Range(0f, 360f), size = 0.78f + 0.46f * rng.NextFloat(), cover = field.Cover(x, z);
                float hedge = cover < 0.3f && farms ? basin.Hedge(x, z) : 0f;
                if (ground.At(x, z) == 2) continue;
                if (cover < 0.02f && hedge < 0.1f)
                {
                    // Long grass and ferns run out into the open from under the last trees; stones lie on what is steep.
                    float fringe = Math.Max(0.68f * WoodlandField.Smooth(0.02f, 0.4f, Beside(field, x, z, 6f)), 0.17f * WoodlandField.Smooth(0.02f, 0.4f, Beside(field, x, z, Fringe)));
                    float shed = slopes ? 0.8f * WoodlandField.Smooth(17f, 30f, layout.Height.SlopeDegrees(x, z)) * WoodlandField.Smooth(-0.2f, 0.15f, Noise.Fbm(seed + 875, x * 0.045f, z * 0.045f, 2)) : 0f;
                    if (roll > Math.Max(fringe, shed) || farms && basin.Biome(x, z).Farm > 0.35f) continue;
                    if (shed > fringe) Put(layout, plants, x, z, kindRoll < 0.72f ? Growth.Stones : Growth.Grass, yaw, kindRoll < 0.72f ? size * 1.5f : size * 0.8f, FloorSlots + k, 46f);
                    else Put(layout, plants, x, z, kindRoll < 0.76f ? Growth.Grass : kindRoll < 0.94f ? Growth.Fern : Growth.Heath, yaw, size * (0.7f + 0.5f * fringe), FloorSlots + k, 38f);
                    continue;
                }
                if (hedge >= 0.1f && cover < 0.3f)
                {
                    if (roll < 0.35f + hedge) Put(layout, plants, x, z, kindRoll < 0.8f ? Growth.Grass : Growth.Fern, yaw, size * 1.1f, FloorSlots + k, 30f);
                    continue;
                }
                float trail = field.Trail(x, z);
                if (trail < 1.9f) continue;
                float conifers = Noise.Fbm(seed + 821, x * 0.0075f, z * 0.0075f, 3), light = WoodlandField.Smooth(0.9f, 0.45f, cover), steep = layout.Height.SlopeDegrees(x, z);
                float heath = WoodlandField.Smooth(-0.06f, 0.2f, Noise.Fbm(seed + 872, x * 0.034f, z * 0.034f, 2) + 0.35f * conifers);
                float fern = WoodlandField.Smooth(-0.02f, 0.2f, Noise.Fbm(seed + 873, x * 0.038f, z * 0.038f, 2) - 0.3f * conifers);
                float grass = Math.Max(light, 0.8f * WoodlandField.Smooth(0.02f, 0.3f, Noise.Fbm(seed + 874, x * 0.046f, z * 0.046f, 2)));
                float stones = 0.02f + 0.1f * WoodlandField.Smooth(12f, 30f, steep), sum = heath + fern + grass + stones;
                // Here a thicket, there bare litter.
                if (roll > (0.1f + 0.82f * Math.Min(1f, Math.Max(heath, Math.Max(fern, grass)))) * Math.Min(1f, 0.25f + cover * 4f)) continue;
                kindRoll *= sum;
                Growth kind = kindRoll < stones ? Growth.Stones : kindRoll < stones + heath ? Growth.Heath : kindRoll < stones + heath + fern ? Growth.Fern : Growth.Grass;
                Put(layout, plants, x, z, kind, yaw, trail < 3f ? size * 0.75f : size, FloorSlots + k, 38f);
            }
            Sort(tile, plants);
            return tile;
        }

        /// <summary>
        /// The size of a bush or a young tree, by a roll from 0 to 1. Young trees stay below three metres: what looks like a
        /// tree can be cut and stands in the way, and they cannot and do not.
        /// </summary>
        public static float BushSize(Growth kind, bool hedge, float roll)
        {
            if (kind == Growth.YoungSpruce) return 0.45f + 0.8f * roll * roll;
            if (!hedge) return 0.65f + 0.55f * roll;
            return kind == Growth.Hazel ? 0.85f + 0.55f * roll : kind == Growth.YoungBirch ? 0.95f + 0.3f * roll : 1.1f + 0.6f * roll;
        }

        /// <summary>Spruce and pine high up and in their own stands, birch at the edges, oak lower down.</summary>
        private static Growth Species(int seed, float x, float z, float high, float cover, float roll, BasinWorld basin)
        {
            float stand = Noise.Fbm(seed + 821, x * 0.0075f, z * 0.0075f, 3), poor = Noise.Fbm(seed + 822, x * 0.011f, z * 0.011f, 2);
            float cold = basin != null ? WoodlandField.Smooth(90f, 280f, high) : WoodlandField.Smooth(60f, 150f, high);
            float conifers = Math.Max(0.06f, Math.Min(0.94f, 0.5f + stand * 1.5f + cold * 0.45f - 0.25f * WoodlandField.Smooth(0.6f, 0.2f, cover)));
            if (roll < 0.025f) return Growth.DeadTree;
            roll = (roll - 0.025f) / 0.975f;
            if (roll < conifers) return roll < conifers * Math.Max(0.12f, Math.Min(0.92f, 0.62f + poor * 1.1f)) ? Growth.Spruce : Growth.Pine;
            float birches = Math.Max(0.2f, Math.Min(0.95f, 0.42f + cold * 0.5f + poor * 0.7f + 0.35f * WoodlandField.Smooth(0.7f, 0.25f, cover)));
            return (roll - conifers) / (1f - conifers) < birches ? Growth.Birch : Growth.Oak;
        }

        private static void Sort(Tile tile, List<Plant> plants)
        {
            const float cell = WorldLayout.ChunkSize / Tile.Side;
            var of = new int[plants.Count];
            for (int i = 0; i < of.Length; i++)
            {
                int cx = Math.Max(0, Math.Min(Tile.Side - 1, (int)((plants[i].X - tile.X * WorldLayout.ChunkSize) / cell)));
                int cz = Math.Max(0, Math.Min(Tile.Side - 1, (int)((plants[i].Z - tile.Z * WorldLayout.ChunkSize) / cell)));
                of[i] = cz * Tile.Side + cx;
                tile.First[of[i] + 1]++;
            }
            for (int c = 0; c < Tile.Side * Tile.Side; c++) tile.First[c + 1] += tile.First[c];
            var next = (int[])tile.First.Clone();
            tile.Plants = new Plant[of.Length];
            for (int i = 0; i < of.Length; i++) tile.Plants[next[of[i]]++] = plants[i];
        }

        /// <summary>Marks everything the woodland keeps clear of: roads, water's edge, buildings, things standing about, nodes, paths to doors.</summary>
        private static void Block(WorldLayout layout, ChunkContent chunk, int tx, int tz, WoodlandGround ground)
        {
            Vec3 spawn = layout.PlayerSpawn;
            ground.Disc(spawn.X, spawn.Z, 9f, 11f);
            if (layout.Chunks is BasinWorld basin) basin.BlockWoodland(ground, chunk);
            else
            {
                foreach (RoadPath r in layout.Roads) ground.Road(r);
                foreach (PoiInfo p in layout.Pois)
                    if (p.Kind != "lake") ground.Disc(p.Center.X, p.Center.Z, p.Radius + 2f, p.Radius + 4f);
            }
            void All(List<PropPlacement> props, List<NodeSeed> nodes, List<ContainerSeed> containers, List<FixtureSeed> fixtures, List<VehicleSeed> vehicles, List<SurvivorSeed> survivors, List<AnimalSeed> animals, List<PlacedPlan> plans, List<Vec3> infected)
            {
                foreach (PropPlacement p in props) ground.Box(p.Position.X, p.Position.Z, p.Size.X * 0.5f, p.Size.Z * 0.5f, p.Yaw, 1.6f, 3.4f);
                foreach (NodeSeed n in nodes)
                {
                    bool tree = n.DefId.StartsWith("tree_", StringComparison.Ordinal);
                    ground.Disc(n.Position.X, n.Position.Z, tree ? 0.9f : 1.5f, tree ? 2.4f : 2.8f);
                }
                foreach (ContainerSeed c in containers) ground.Disc(c.Position.X, c.Position.Z, 1.8f, 2.8f);
                foreach (FixtureSeed f in fixtures) ground.Disc(f.Position.X, f.Position.Z, 2.2f, 3.2f);
                foreach (VehicleSeed v in vehicles) ground.Disc(v.Position.X, v.Position.Z, 3.6f, 4.6f);
                foreach (SurvivorSeed s in survivors) ground.Disc(s.Position.X, s.Position.Z, 2.5f, 3.5f);
                foreach (AnimalSeed a in animals) ground.Disc(a.Position.X, a.Position.Z, 5f, 7f);
                foreach (PlacedPlan p in plans) ground.Box(p.Origin.X, p.Origin.Z, p.Plan.Width * 0.5f, p.Plan.Depth * 0.5f, p.Yaw, 2.5f, 4.2f);
                foreach (Vec3 s in infected) ground.Disc(s.X, s.Z, 1.2f, 1.8f);
            }
            if (chunk != null)
            {
                All(chunk.Props, chunk.Nodes, chunk.Containers, chunk.Fixtures, chunk.Vehicles, chunk.Survivors, chunk.Animals, chunk.Plans, chunk.ZombieSpawns);
                foreach (PropPlacement p in chunk.Blocks) ground.Box(p.Position.X, p.Position.Z, p.Size.X * 0.5f, p.Size.Z * 0.5f, p.Yaw, 1.6f, 3.4f);
                foreach (RoadPath r in chunk.Streets) ground.Road(r);
                foreach ((Vec3 at, float _, ChunkContent.Kerb _) in chunk.StreetSides) ground.Disc(at.X, at.Z, 1.5f, 3f);
                foreach ((Vec3 at, float _) in chunk.TownLamps) ground.Disc(at.X, at.Z, 1.2f, 2.5f);
            }
            else All(layout.Props, layout.Nodes, layout.Containers, layout.Fixtures, layout.Vehicles, layout.Survivors, layout.Animals, layout.Plans, layout.ZombieSpawnPoints);
        }
    }

    /// <summary>One tile's ground in squares of half a metre: 2 where nothing of the woodland may stand, 1 where no tree may.</summary>
    public sealed class WoodlandGround
    {
        private const int Side = 1024;
        private const float Cell = WorldLayout.ChunkSize / Side;
        private readonly byte[] _taken = new byte[Side * Side];
        private readonly float _x, _z;

        public WoodlandGround(float x, float z)
        {
            _x = x;
            _z = z;
        }

        public int At(float x, float z)
        {
            int i = (int)((x - _x) / Cell), j = (int)((z - _z) / Cell);
            return (uint)i < Side && (uint)j < Side ? _taken[j * Side + i] : 2;
        }

        public void Disc(float x, float z, float nothing, float noTree) => Box(x, z, 0f, 0f, 0f, nothing, noTree);

        public void Way(Vec3 a, Vec3 b, float nothing, float noTree)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z;
            Box((a.X + b.X) * 0.5f, (a.Z + b.Z) * 0.5f, 0f, (float)Math.Sqrt(dx * dx + dz * dz) * 0.5f, (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI), nothing, noTree);
        }

        public void Road(RoadPath r)
        {
            bool foot = r.FootOnly;
            for (int i = 0; i + 1 < r.Points.Count; i++) Way(r.Points[i], r.Points[i + 1], r.Width * 0.5f + (foot ? 0.6f : 1.7f), r.Width * 0.5f + (r.Rail ? 5f : foot ? 1.6f : 3f));
        }

        /// <summary>A turned rectangle, and what lies within two distances of it.</summary>
        public void Box(float x, float z, float hx, float hz, float yaw, float nothing, float noTree)
        {
            double a = yaw * Math.PI / 180.0;
            float cs = (float)Math.Cos(a), sn = (float)Math.Sin(a);
            float wide = Math.Abs(cs) * hx + Math.Abs(sn) * hz + noTree, deep = Math.Abs(sn) * hx + Math.Abs(cs) * hz + noTree;
            int i0 = Math.Max(0, (int)Math.Floor((x - wide - _x) / Cell)), i1 = Math.Min(Side - 1, (int)Math.Floor((x + wide - _x) / Cell));
            int j0 = Math.Max(0, (int)Math.Floor((z - deep - _z) / Cell)), j1 = Math.Min(Side - 1, (int)Math.Floor((z + deep - _z) / Cell));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    int k = j * Side + i;
                    if (_taken[k] == 2) continue;
                    float dx = _x + (i + 0.5f) * Cell - x, dz = _z + (j + 0.5f) * Cell - z;
                    float u = Math.Max(0f, Math.Abs(dx * cs - dz * sn) - hx), v = Math.Max(0f, Math.Abs(dx * sn + dz * cs) - hz), d = u * u + v * v;
                    if (d <= nothing * nothing) _taken[k] = 2;
                    else if (d <= noTree * noTree) _taken[k] = 1;
                }
        }
    }
}
