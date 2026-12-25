using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Answers "inside which building is this point?" from the generated layout: the city's blocks, planned buildings and
    /// single houses. It reads only chunks that already exist and never makes any, and it is only an index, so it is not saved.
    /// </summary>
    public sealed class BuildingFootprints
    {
        /// <summary>No building stands at the point.</summary>
        public const long Outside = 0;

        private const float Cell = 32f;

        /// <summary>Half the longest building diagonal: how far a neighbouring chunk's buildings reach over the border.</summary>
        private const float Reach = 48f;

        /// <summary>Extra room around each wall for callers that need space for a body.</summary>
        private const float MaxMargin = 1.5f;

        private const int ChunkLimit = 96;

        private struct Box
        {
            public long Id;
            public float X, Z, Cos, Sin, HalfX, HalfZ, Top;
        }

        private readonly Dictionary<long, List<Box>> _cells = new Dictionary<long, List<Box>>();
        private readonly HashSet<long> _chunks = new HashSet<long>();
        private WorldLayout _layout;

        /// <summary>
        /// The building whose walls (grown by <paramref name="margin"/> metres) enclose a point, as a number that is the
        /// same wherever in it one stands, or <see cref="Outside"/>. Ground not generated yet counts as open.
        /// </summary>
        public long At(WorldLayout layout, Vec3 p, float margin = 0f)
        {
            if (layout == null) return Outside;
            Index(layout, p);
            if (!_cells.TryGetValue(Key(p.X, p.Z), out List<Box> boxes)) return Outside;
            margin = Math.Min(margin, MaxMargin);
            foreach (Box b in boxes)
            {
                if (p.Y > b.Top) continue;
                float dx = p.X - b.X, dz = p.Z - b.Z;
                if (Math.Abs(dx * b.Cos - dz * b.Sin) <= b.HalfX + margin && Math.Abs(dx * b.Sin + dz * b.Cos) <= b.HalfZ + margin) return b.Id;
            }
            return Outside;
        }

        private static long Key(float x, float z) => ((long)(int)Math.Floor(x / Cell) << 32) ^ (uint)(int)Math.Floor(z / Cell);

        private void Index(WorldLayout layout, Vec3 p)
        {
            if (!ReferenceEquals(layout, _layout))
            {
                _layout = layout;
                Clear();
            }
            if (!layout.IsChunked)
            {
                if (!_chunks.Add(0)) return;
                long id = 1;
                foreach (PropPlacement prop in layout.Props) Add(prop, id++);
                foreach (PlacedPlan plan in layout.Plans) Add(plan, id++);
                return;
            }
            // Descriptors never change, so forgetting them all and reading the near ones again is safe.
            if (_chunks.Count >= ChunkLimit) Clear();
            int x0 = WorldLayout.ChunkOf(p.X - Reach), x1 = WorldLayout.ChunkOf(p.X + Reach);
            int z0 = WorldLayout.ChunkOf(p.Z - Reach), z1 = WorldLayout.ChunkOf(p.Z + Reach);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    long key = ChunkContent.ChunkKey(x, z);
                    if (_chunks.Contains(key)) continue;
                    ChunkContent c = layout.GetChunk(x, z);
                    if (c == null) continue;
                    _chunks.Add(key);
                    long id = (((long)(x & 0xFFFF) << 16) | (long)(z & 0xFFFF)) * 65536L + 1;
                    foreach (PropPlacement block in c.Blocks) Add(block, id++);
                    foreach (PropPlacement prop in c.Props) Add(prop, id++);
                    foreach (PlacedPlan plan in c.Plans) Add(plan, id++);
                }
        }

        private void Clear()
        {
            _cells.Clear();
            _chunks.Clear();
        }

        /// <summary>Things with a size that nobody is ever inside of.</summary>
        private static bool Enclosed(PropPlacement p) => p.Size.Y >= 2.2f && p.Size.X >= 2.5f && p.Size.Z >= 2.5f && p.Kind != "landing" && p.Kind != "bridge";

        private void Add(PropPlacement p, long id)
        {
            if (Enclosed(p)) Add(p.Position, p.Yaw, p.Size.X, p.Size.Z, p.Size.Y, id);
        }

        private void Add(PlacedPlan p, long id)
        {
            if (p.Plan != null) Add(p.Origin, p.Yaw, p.Plan.Width, p.Plan.Depth, p.Plan.TotalHeight, id);
        }

        private void Add(Vec3 at, float yaw, float width, float depth, float height, long id)
        {
            double r = yaw * Math.PI / 180.0;
            var box = new Box
            {
                Id = id, X = at.X, Z = at.Z, Cos = (float)Math.Cos(r), Sin = (float)Math.Sin(r), HalfX = width * 0.5f, HalfZ = depth * 0.5f, Top = at.Y + height
            };
            float ex = Math.Abs(box.Cos) * box.HalfX + Math.Abs(box.Sin) * box.HalfZ + MaxMargin;
            float ez = Math.Abs(box.Sin) * box.HalfX + Math.Abs(box.Cos) * box.HalfZ + MaxMargin;
            for (float z = (float)Math.Floor((at.Z - ez) / Cell) * Cell; z <= at.Z + ez; z += Cell)
                for (float x = (float)Math.Floor((at.X - ex) / Cell) * Cell; x <= at.X + ex; x += Cell)
                {
                    long key = Key(x, z);
                    if (!_cells.TryGetValue(key, out List<Box> list)) _cells[key] = list = new List<Box>(4);
                    list.Add(box);
                }
        }
    }
}
