using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    // Where the woodland of the basin and the coast stands, and the land cover without the steps of its survey.
    public sealed partial class BasinWorld
    {
        /// <summary>How strong the forest is at a place (0 to 1): the rule the generator's own trees follow, softened, and copses between.</summary>
        internal float WoodStrength(float x, float z)
        {
            if (IsCoast)
            {
                _coast.Shares(x, z, out float farm, out float wood, out float town);
                return wood > 0.95f ? wood : Math.Max(wood, Copse(x, z) * S(0.12f, 0f, farm * S(6600f, 6400f, z) + town) * S(14.9f, 15.4f, _coast.Height(x, z)));
            }
            // Greater Millbrook keeps the forests of its own generator.
            if (x < BlockSize && z < BlockSize) return S(-0.14f, 0.2f, WorldGenerator.RegionForest(_seed, x, z));
            BiomeSample b = Biome(x, z);
            float low = S(560f, 480f, Terrain(x, z)), forest = S(0.14f, 0.55f, b.Forest * low);
            return forest > 0.95f ? forest : Math.Max(forest, Copse(x, z) * low * S(0.3f, 0.1f, b.Farm + b.City + b.Marsh + b.Badlands + b.Beach + b.Lakes + b.Snow));
        }

        /// <summary>Copses stand about the open country, a few dozen trees each.</summary>
        private float Copse(float x, float z) => S(0.22f, 0.4f, Noise.Fbm(_seed + 871, x * 0.015f, z * 0.015f, 2));

        /// <summary>The share of a kind of land cover round a place: the survey's squares of 8 m, blurred over 24 m.</summary>
        private float Mask(float x, float z, int kind) => _coast.Share(x, z, kind);

        /// <summary>Whether a tile has farmland, and so hedges.</summary>
        internal bool HasFarms(float minX, float minZ)
        {
            for (int i = 0; i < 25; i++)
                if (Biome(minX + (i % 5 + 0.5f) * 102.4f, minZ + (i / 5 + 0.5f) * 102.4f).Farm > 0.4f) return true;
            return false;
        }

        /// <summary>0 to 1: how much a place belongs to the hedge along a field's boundary. There are gaps in it to pass through.</summary>
        internal float Hedge(float x, float z)
        {
            float edge = FieldPattern.Edge(x, z, out int column, out int row, out float wx, out float wz);
            if (edge > 3.4f) return 0f;
            if (HedgeAlong(column, row, wx, wz) > HedgeEnds || Biome(x, z).Farm < 0.4f) return 0f;
            return S(3.4f, 2.2f, edge);
        }

        private const float HedgeEnds = 0.42f;

        private float HedgeAlong(int column, int row, float wx, float wz) => Noise.Value(_seed + 861 + column * 7 + row * 13, wx * 0.045f, wz * 0.045f);

        /// <summary>0 to 1: whether a hedge stands at a place on the boundary of a field (see <see cref="FieldPattern.Edge"/>), for what lies under it on the ground.</summary>
        public float HedgeStands(int column, int row, float wx, float wz) => S(HedgeEnds + 0.06f, HedgeEnds - 0.06f, HedgeAlong(column, row, wx, wz));

        /// <summary>
        /// The biome mix as the ground shows it. The coast's survey knows one kind of cover for each 8 m, whose steps would show
        /// as straight edges: here each kind fades into the next along a bent line.
        /// </summary>
        public BiomeSample GroundBiome(float x, float z)
        {
            if (!IsCoast) return Biome(x, z);
            float u = x + Noise.Fbm(_seed + 811, x * 0.05f, z * 0.05f, 2) * 11f, v = z + Noise.Fbm(_seed + 812, x * 0.05f, z * 0.05f, 2) * 11f;
            _coast.Shares(u, v, out float farm, out float wood, out float town);
            return new BiomeSample
            {
                City = 0.8f * town, Farm = 0.8f * farm * S(6600f, 6400f, z), Forest = 0.05f + 0.79f * wood,
                Mountain = 0.65f * S(7650f, 7950f, z), Beach = S(14.95f, 14.65f, _coast.Height(x, z))
            };
        }

        private sealed partial class CoastSurvey
        {
            /// <summary>The share of one kind of cover round a place.</summary>
            public float Share(float x, float z, int kind)
            {
                Shares(x, z, out float farm, out float wood, out float town);
                return kind == 1 ? farm : kind == 2 ? wood : town;
            }

            /// <summary>The shares of farmland, wood and town in the survey's squares round a place, the nearest counting most.</summary>
            public void Shares(float x, float z, out float farm, out float wood, out float town)
            {
                farm = wood = town = 0f;
                float u = x / 8f, v = z / 8f;
                int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
                float tu = u - i, tv = v - j;
                // A quadratic spline over 3 by 3 would centre on squares; this tent over 4 by 4 is as smooth and needs no case.
                float all = 0f;
                for (int b = -1; b <= 2; b++)
                {
                    float wv = 2f - Math.Abs(b - tv);
                    if (wv <= 0f) continue;
                    int row = Math.Max(0, Math.Min(Side - 1, j + b)) * Side;
                    for (int a = -1; a <= 2; a++)
                    {
                        float w = wv * (2f - Math.Abs(a - tu));
                        if (w <= 0f) continue;
                        int cover = _samples[row + Math.Max(0, Math.Min(Side - 1, i + a))] & 3;
                        all += w;
                        if (cover == 1) farm += w;
                        else if (cover == 2) wood += w;
                        else if (cover == 3) town += w;
                    }
                }
                farm /= all;
                wood /= all;
                town /= all;
            }
        }

        /// <summary>Marks what the woodland keeps clear of and only the basin knows: its roads and rails, villages, stops, neighbouring houses and the paths to their doors.</summary>
        internal void BlockWoodland(WoodlandGround ground, ChunkContent c)
        {
            const float size = WorldLayout.ChunkSize;
            var seen = new HashSet<int>();
            for (float z = c.MinZ - 8f; z < c.MinZ + size + SegCell; z += SegCell - 1f)
                for (float x = c.MinX - 8f; x < c.MinX + size + SegCell; x += SegCell - 1f)
                {
                    List<int> list = Lookup(_segIndex, SegCell, Math.Min(x, c.MinX + size + 8f), Math.Min(z, c.MinZ + size + 8f));
                    if (list == null) continue;
                    foreach (int id in list)
                        if (seen.Add(id)) ground.Way(_segs[id].A, _segs[id].B, _segs[id].Half + (_segs[id].Rail ? 2.5f : 1.7f), _segs[id].Half + (_segs[id].Rail ? 5f : 3f));
                }
            foreach (Village v in _villages)
                if (Math.Abs(v.Center.X - c.MinX - size * 0.5f) < size + v.Radius && Math.Abs(v.Center.Z - c.MinZ - size * 0.5f) < size + v.Radius)
                    ground.Disc(v.Center.X, v.Center.Z, v.Radius + 20f, v.Radius + 22f);
            foreach (TransitStop s in _stops)
            {
                if (Math.Abs(s.Position.X - c.MinX - size * 0.5f) > size || Math.Abs(s.Position.Z - c.MinZ - size * 0.5f) > size) continue;
                ground.Disc(s.Position.X, s.Position.Z, 18f, 20f);
                ground.Way(s.Position, s.Approach, 4f, 5f);
            }
            if (IsCoast)
            {
                for (int j = Math.Max(0, c.Z - 1); j <= Math.Min(19, c.Z + 1); j++)
                    for (int i = Math.Max(0, c.X - 1); i <= Math.Min(19, c.X + 1); i++)
                    {
                        List<CoastSurvey.Lot> lots = _coast.Lots[i + 20 * j];
                        if (lots == null) continue;
                        foreach (CoastSurvey.Lot lot in lots)
                        {
                            ground.Box(lot.Centre.X, lot.Centre.Z, lot.Width * 0.5f, lot.Depth * 0.5f, lot.Yaw, 2f, 4f);
                            Vec3 door = lot.Centre + WorldGenerator.Rotate(new Vec3(0f, 0f, lot.Depth * 0.5f), lot.Yaw);
                            ground.Way(door, lot.Road, 1.6f, 2.8f);
                        }
                    }
                return;
            }
            if (c.MinX >= BlockSize || c.MinZ >= BlockSize) return;
            foreach (RoadPath r in _region.Roads) ground.Road(r);
            foreach (PoiInfo p in _region.Pois)
                if (p.Kind != "lake") ground.Disc(p.Center.X, p.Center.Z, p.Radius + 2f, p.Radius + 4f);
        }
    }
}
