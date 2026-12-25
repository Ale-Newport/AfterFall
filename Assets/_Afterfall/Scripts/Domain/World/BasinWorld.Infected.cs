using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// How crowded with infected each piece of the open world is at full strength. It reads the plan of the world only (land
    /// use, surveyed buildings, villages), so any square can be asked about without generating its chunk.
    /// </summary>
    public sealed partial class BasinWorld
    {
        private Dictionary<long, int> _regionInfected;

        /// <summary>
        /// Infected in the square of <paramref name="size"/> metres whose lowest corner is (x, z). Squares are 64 m and line
        /// up with the chunks. Negative where nobody can stand: open water or beyond the edge.
        /// </summary>
        internal float InfectedAt(float x, float z, float size)
        {
            float mx = x + size * 0.5f, mz = z + size * 0.5f;
            if (IsCoast ? x < 0f || z < 0f || x + size > _layout.Size || z + size > _layout.Size : mx < 0f || mz < 0f || mx > WorldSize || mz > WorldSize) return -1f;
            float around = size * 0.36f;
            if (Wet(mx, mz) && Wet(mx - around, mz - around) && Wet(mx + around, mz - around) && Wet(mx - around, mz + around) && Wet(mx + around, mz + around)) return -1f;
            return IsCoast ? CoastInfected(x, z, size) : BasinInfected(x, z, size);
        }

        private bool Wet(float x, float z)
        {
            if (IsCoast) return _coast.Height(x, z) < Sea + 0.4f || _layout.CoarseWaterAt(x, z, out _);
            return OverWater(x, z, 0f) || CoarseHeight(x, z) < Sea + 0.4f;
        }

        private float CoastInfected(float x, float z, float size)
        {
            float mx = x + size * 0.5f, mz = z + size * 0.5f, people = 0f;
            int chunk = WorldLayout.ChunkOf(mx) + 20 * WorldLayout.ChunkOf(mz);
            List<CoastSurvey.Lot> lots = chunk >= 0 && chunk < _coast.Lots.Length ? _coast.Lots[chunk] : null;
            if (lots != null)
                foreach (CoastSurvey.Lot lot in lots)
                {
                    if (lot.Centre.X < x || lot.Centre.X >= x + size || lot.Centre.Z < z || lot.Centre.Z >= z + size) continue;
                    // A quarter of the square under roofs is a full street of that kind of building.
                    people += Math.Min(1f, lot.Width * lot.Depth * 4f / (size * size)) * PeoplePer(lot.Kind, lot.Floors);
                }
            if (people > 0f)
            {
                people = Math.Min(12f, people);
                foreach (PoiInfo poi in _layout.Pois)
                    if (poi.Risk == "High" && Vec3.DistanceXZ(poi.Center, new Vec3(mx, 0f, mz)) < poi.Radius) return people * 1.5f;
                return people;
            }
            BiomeSample land = _coast.Biome(mx, mz);
            return land.City > 0f ? 0.7f : land.Farm > 0f ? 0.4f : land.Mountain > 0f ? 0.06f : 0.15f;
        }

        /// <summary>Full strength of a street of semis, terraces, mid-rise blocks, sheds, a church or towers.</summary>
        private static float PeoplePer(int kind, int floors)
        {
            switch (kind)
            {
                case 0: return 3f;
                case 1: return 3.5f;
                case 2: return floors >= 5 ? 8f : 6f;
                case 3: return 4f;
                case 4: return 3f;
                default: return 10f;
            }
        }

        private float BasinInfected(float x, float z, float size)
        {
            float mx = x + size * 0.5f, mz = z + size * 0.5f;
            if (mx < BlockSize && mz < BlockSize)
            {
                // Millbrook's own block keeps the places its generator marked.
                Dictionary<long, int> marked = System.Threading.Volatile.Read(ref _regionInfected) ?? CountRegion(size);
                marked.TryGetValue(((long)(int)Math.Floor(x / size) << 32) ^ (uint)(int)Math.Floor(z / size), out int n);
                return n * 1.5f + 0.15f;
            }
            var centre = new Vec3(mx, 0f, mz);
            foreach (Village v in _villages)
                if (Vec3.DistanceXZ(v.Center, centre) < v.Radius + size * 0.5f) return v.Kind == "town" ? 3f : v.Kind == "outpost" ? 2f : 1.5f;
            float density = CityDensity(mx, mz);
            // Semis at the edge, terraces and mansion blocks further in, towers in the middle.
            if (density > 0.08f) return 1.6f + 8.4f * density;
            BiomeSample land = Biome(mx, mz);
            return land.Farm > 0.4f ? 0.4f : land.Mountain > 0.6f || land.Snow > 0.4f ? 0.05f : 0.15f;
        }

        private Dictionary<long, int> CountRegion(float size)
        {
            var marked = new Dictionary<long, int>();
            foreach (Vec3 p in _region.ZombieSpawnPoints)
            {
                long key = ((long)(int)Math.Floor(p.X / size) << 32) ^ (uint)(int)Math.Floor(p.Z / size);
                marked.TryGetValue(key, out int n);
                marked[key] = n + 1;
            }
            System.Threading.Volatile.Write(ref _regionInfected, marked);
            return marked;
        }
    }
}
