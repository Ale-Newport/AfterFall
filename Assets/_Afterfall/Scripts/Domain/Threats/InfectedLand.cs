using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Threats
{
    /// <summary>
    /// The land divided into 64 m squares and how many infected each holds at full strength. A pure function of the seed and
    /// the place: the same whatever order squares are asked about, in every kind of world, without generating any ground.
    /// </summary>
    public sealed class InfectedLand
    {
        /// <summary>Side of a square in metres (eight to a chunk).</summary>
        public const float Size = 64f;

        /// <summary>No infected belong within this distance of where a new game begins.</summary>
        public const float QuietStart = 100f;

        /// <summary>Beyond this distance from the start the land is as full as anywhere else.</summary>
        private const float QuietEdge = 280f;

        private const float PerMarkedPoint = 2.5f, Wild = 0.25f;
        private const int CacheLimit = 8192;

        private readonly WorldState _world;
        private readonly Dictionary<long, float> _full = new Dictionary<long, float>();
        private Dictionary<long, List<Vec3>> _marked;

        public InfectedLand(WorldState world)
        {
            _world = world;
        }

        public static int Of(float coordinate) => (int)Math.Floor(coordinate / Size);
        public static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        public static long KeyOf(Vec3 p) => Key(Of(p.X), Of(p.Z));

        public static void FromKey(long key, out int x, out int z)
        {
            z = (int)(key & 0xFFFFFFFF);
            x = (int)((key ^ (uint)z) >> 32);
        }

        /// <summary>The middle of a square (its height is not looked up).</summary>
        public static Vec3 Centre(long key)
        {
            FromKey(key, out int x, out int z);
            return new Vec3((x + 0.5f) * Size, 0f, (z + 0.5f) * Size);
        }

        /// <summary>Infected in a square at full strength and normal density; negative where nobody can stand.</summary>
        public float Full(long key)
        {
            if (_full.TryGetValue(key, out float full)) return full;
            if (_full.Count >= CacheLimit) _full.Clear();
            full = Work(key);
            _full[key] = full;
            return full;
        }

        public bool Habitable(long key) => Full(key) >= 0f;

        /// <summary>
        /// How many infected belong in a square when <paramref name="share"/> of its full strength is about. The fraction left
        /// over becomes a whole one in some squares, chosen by the seed, so the number only ever grows with the share.
        /// </summary>
        public int Holds(long key, float share)
        {
            float full = Full(key);
            if (full <= 0f || share <= 0f) return 0;
            FromKey(key, out int x, out int z);
            return (int)Math.Floor(full * share + Noise.Hash01(_world.Seed ^ 0x1D5A11, x, z) * 0.9999f);
        }

        /// <summary>Places in a square the generator marked for infected, if it marked any (null otherwise).</summary>
        public List<Vec3> Marked(long key)
        {
            WorldLayout l = _world.Layout;
            if (l == null) return null;
            if (l.IsChunked)
            {
                Vec3 c = Centre(key);
                ChunkContent chunk = l.GetChunk(WorldLayout.ChunkOf(c.X), WorldLayout.ChunkOf(c.Z));
                return chunk?.ZombieSpawns;
            }
            if (_marked == null)
            {
                _marked = new Dictionary<long, List<Vec3>>();
                foreach (Vec3 p in l.ZombieSpawnPoints)
                {
                    long k = KeyOf(p);
                    if (!_marked.TryGetValue(k, out List<Vec3> list)) _marked[k] = list = new List<Vec3>();
                    list.Add(p);
                }
            }
            return _marked.TryGetValue(key, out List<Vec3> marked) ? marked : null;
        }

        private float Work(long key)
        {
            WorldLayout l = _world.Layout;
            FromKey(key, out int cx, out int cz);
            float x = cx * Size, z = cz * Size;
            float full;
            if (l.Chunks is BasinWorld basin) full = basin.InfectedAt(x, z, Size);
            else
            {
                Vec3 c = Centre(key);
                if (!l.IsInsideMap(c.X, c.Z, 8f)) return -1f;
                const float r = Size * 0.36f;
                if (l.IsWater(c.X, c.Z) && l.IsWater(c.X - r, c.Z - r) && l.IsWater(c.X + r, c.Z - r) && l.IsWater(c.X - r, c.Z + r) && l.IsWater(c.X + r, c.Z + r)) return -1f;
                full = Wild + (Marked(key)?.Count ?? 0) * PerMarkedPoint;
            }
            if (full <= 0f) return full;
            // The nearest corner of the square decides, so none of it lies inside the quiet circle.
            Vec3 start = l.PlayerSpawn;
            float dx = Math.Max(0f, Math.Max(x - start.X, start.X - (x + Size))), dz = Math.Max(0f, Math.Max(z - start.Z, start.Z - (z + Size)));
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            return d <= QuietStart ? 0f : full * Math.Min(1f, 0.35f + 0.65f * (d - QuietStart) / (QuietEdge - QuietStart));
        }
    }
}
