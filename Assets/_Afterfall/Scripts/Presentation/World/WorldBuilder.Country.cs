using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The open country's ground: the forest floor lies where the woodland stands, trails are trodden through it, stones
    // run down the slope from the boulders, and the farmland is worked field by field.
    public static partial class WorldBuilder
    {
        /// <summary>
        /// The heights under a paint worker's rows, each sampled once: the slope comes from the rows above and below, over
        /// the spacing of the height field.
        /// </summary>
        private sealed class Relief
        {
            private readonly WorldLayout _layout;
            private readonly float _x, _z, _cell, _run;
            private readonly int _res, _reach;
            private readonly float[][] _rows;
            private int _row = int.MinValue;

            public Relief(WorldLayout layout, float x, float z, float cell, int res)
            {
                _layout = layout;
                _x = x;
                _z = z;
                _cell = cell;
                _res = res;
                _reach = Mathf.Max(1, Mathf.RoundToInt(layout.Height.CellSize / cell));
                _run = 1f / (2f * _reach * cell);
                _rows = new float[_reach * 2 + 1][];
                for (int i = 0; i < _rows.Length; i++) _rows[i] = new float[res + _reach * 2];
            }

            public void BeginRow(int row)
            {
                bool next = row == _row + 1;
                _row = row;
                if (next)
                {
                    float[] first = _rows[0];
                    for (int i = 1; i < _rows.Length; i++) _rows[i - 1] = _rows[i];
                    _rows[_rows.Length - 1] = first;
                    Fill(first, row + _reach);
                    return;
                }
                for (int i = 0; i < _rows.Length; i++) Fill(_rows[i], row + i - _reach);
            }

            private void Fill(float[] into, int row)
            {
                float z = _z + row * _cell;
                for (int i = 0; i < into.Length; i++) into[i] = _layout.HeightAt(_x + (i - _reach) * _cell, z);
            }

            public float Height(int x) => _rows[_reach][x + _reach];

            /// <summary>Degrees.</summary>
            public float Slope(int x)
            {
                float[] here = _rows[_reach];
                float dx = (here[x + _reach * 2] - here[x]) * _run, dz = (_rows[_reach * 2][x + _reach] - _rows[0][x + _reach]) * _run;
                return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
            }
        }

        /// <summary>
        /// Meadow, drying out in drifts of a hundred metres that the ground's own patches make ragged, then the forest and
        /// its trails, and what the slopes shed. Returns how much of a forest floor it is here.
        /// </summary>
        private static float PaintCountry(WoodlandField woods, Stamps stamps, int si, int seed, float x, float z, float h, float slope, float water, bool region, float n1, float n2, float n3, float n4, float[] w)
        {
            w[TerrainSurfaces.Meadow] = 1f;
            float land = Noise.Fbm(seed + 505, x * 0.0065f, z * 0.0065f, 2);
            float lakeLush = Smooth(water + 6f, water + 2f, h);
            float dry = Smooth(0.08f, 0.5f, land * 0.9f + n1 * 0.5f + n2 * 0.22f + n3 * 0.14f + (region ? Smooth(70f, 130f, h) : Smooth(32f, 60f, h)) * 0.3f + Smooth(8f, 24f, slope) * 0.32f - lakeLush * 0.4f);
            Over(w, TerrainSurfaces.DryGrass, dry * 0.85f);

            float cover = woods.Cover(x, z);
            float forest = cover > 0.01f ? Smooth(0.14f, 0.52f, cover + n3 * 0.2f + n2 * 0.16f) * 0.93f : 0f;
            float litter = Mathf.Max(forest, stamps.Forest[si]);
            Over(w, TerrainSurfaces.DryGrass, Smooth(0f, 0.1f, cover) * (0.4f + 0.3f * n3)); // nobody mows the edge
            Over(w, TerrainSurfaces.ForestFloor, litter);
            if (forest > 0.05f)
            {
                // Grass and moss where light falls in, bare damp soil where none does.
                Over(w, TerrainSurfaces.Meadow, forest * Smooth(0.08f, 0.42f, n1 * 0.5f + n2 * 0.7f + n3 * 0.35f) * 0.62f);
                Over(w, TerrainSurfaces.Dirt, forest * Smooth(0.1f, 0.5f, n3 * 0.3f - n1 * 0.7f - n2 * 0.5f) * 0.42f);
                float trail = woods.Trail(x, z);
                if (trail < 4f)
                {
                    float trodden = Smooth(1.5f, 0.5f, trail + n3 * 0.45f);
                    Over(w, TerrainSurfaces.DryGrass, Smooth(3.2f, 1.4f, trail + n3 * 0.8f) * 0.3f);
                    Over(w, TerrainSurfaces.Dirt, trodden * 0.88f);
                    Over(w, TerrainSurfaces.Gravel, trodden * Smooth(0.25f, 0.75f, n4) * 0.3f);
                }
            }

            // Bare, trampled patches in the open.
            Over(w, TerrainSurfaces.Dirt, Smooth(0.46f, 0.72f, n2 + n3 * 0.3f + dry * 0.1f) * 0.45f * (1f - litter));

            // A slope loses its grass in places: earth, then scree in tongues, and bare rock where nothing holds.
            float steep = slope + n3 * 6f + n4 * 2f;
            float rock = Smooth(29f, 41f, steep + n2 * 9f);
            float rockLine = region ? 125f : 52f;
            float high = Smooth(rockLine, rockLine + 10f, h + n2 * 8f) * Smooth(0.14f, 0.42f, n2 + n3 * 0.45f);
            if (region) high = Mathf.Max(high, Smooth(170f, 190f, h + n2 * 10f));
            // Level ground keeps its soil; so does what the trees hold.
            rock = Mathf.Max(rock, high * Smooth(9f, 19f, steep) * (1f - forest * 0.85f));
            // It comes through in ribs and ledges with grass between them, whole only where it is really steep.
            rock *= Smooth(-0.12f, 0.16f, n3 * 0.8f + n4 * 0.45f + (slope - 36f) * 0.045f);
            if (steep > 15f)
            {
                float worn = Smooth(16f, 28f, steep) * (1f - rock);
                Over(w, TerrainSurfaces.Dirt, worn * Smooth(-0.05f, 0.35f, n3 - n2) * 0.45f);
                Over(w, TerrainSurfaces.Gravel, worn * Smooth(0.02f, 0.4f, n2 * 0.6f + n3 * 0.7f + n4 * 0.3f) * 0.5f);
            }
            Over(w, TerrainSurfaces.Rock, Mathf.Max(rock, stamps.Rock[si]));
            return litter;
        }

        /// <summary>
        /// Ploughed, ripe and grazed fields inside their hedges: strips as the machines left them, the tracks of their
        /// wheels, a worn headland, and leaf litter under the hedge itself.
        /// </summary>
        private static void PaintFields(BasinWorld basin, float farm, float cell, float x, float z, float n1, float n2, float n3, float n4, float[] w)
        {
            float edge = FieldPattern.Edge(x, z, out int column, out int row, out float wx, out float wz);
            float kind = Noise.Hash01(403, column, row), across = Noise.Hash01(404, column, row) < 0.5f ? wx : wz;
            farm = Smooth(0.18f, 0.6f, farm + n3 * 0.12f);
            float bank = farm * Smooth(3f, 1.2f, edge + n3 * 0.6f);
            if (bank > 0.01f)
            {
                // Leaves lie under a hedge; where none stands nobody ploughs either, and rough grass grows.
                float hedge = basin.HedgeStands(column, row, wx, wz);
                Over(w, TerrainSurfaces.ForestFloor, bank * hedge * 0.6f);
                Over(w, TerrainSurfaces.DryGrass, bank * (1f - hedge) * (0.3f + 0.4f * Smooth(-0.2f, 0.3f, n3)));
            }
            float field = farm * Smooth(3.6f, 6f, edge + n3 * 0.8f);
            if (field <= 0.01f) return;
            // Texels of a metre cannot hold a furrow, only the strips a plough leaves.
            float strip = 0.5f + 0.5f * Mathf.Sin(across * (Mathf.PI * 2f / 9f) + n3 * 0.7f);
            float furrow = cell < 0.6f ? 0.5f + 0.5f * Mathf.Sin(across * (Mathf.PI * 2f / 1.6f) + n4 * 0.5f) : 0.5f;
            float wheels = Smooth(1.3f, 0.5f, Mathf.Abs(Mathf.Repeat(across, 21f) - 10.5f)) * Smooth(9f, 13f, edge);
            if (kind < 0.3f)
            {
                // Stubble turned under in strips, straw left between them.
                Over(w, TerrainSurfaces.DryGrass, field * 0.8f);
                Over(w, TerrainSurfaces.Dirt, field * Mathf.Lerp(0.42f, 0.96f, Smooth(0.3f, 0.7f, cell < 0.6f ? furrow : strip)));
                Over(w, TerrainSurfaces.DryGrass, field * Smooth(0.1f, 0.6f, n1 + strip * 0.3f + n3 * 0.2f) * 0.4f);
            }
            else if (kind < 0.66f)
            {
                Over(w, TerrainSurfaces.DryGrass, field * (0.6f + Smooth(0.25f, 0.75f, strip) * 0.35f));
                Over(w, TerrainSurfaces.Meadow, field * Smooth(0.1f, 0.5f, n1 * 0.8f + n2 * 0.3f + n3 * 0.2f) * 0.45f);
                Over(w, TerrainSurfaces.Dirt, field * wheels * 0.55f);
            }
            else
            {
                Over(w, TerrainSurfaces.Meadow, field * (0.72f + strip * 0.12f));
                Over(w, TerrainSurfaces.DryGrass, field * Smooth(0f, 0.5f, n1 * 0.8f + n2 * 0.25f + n3 * 0.2f + strip * 0.08f) * 0.5f);
                Over(w, TerrainSurfaces.Dirt, field * wheels * 0.3f);
            }
            Over(w, TerrainSurfaces.Dirt, field * Smooth(9f, 6.5f, edge) * Smooth(-0.1f, 0.3f, n3 + n4 * 0.4f) * 0.4f);
        }

        /// <summary>
        /// What the woodland's plants leave on the ground: litter under trees that stand in the open, a ring of soil at a
        /// trunk, and the stones a boulder has shed down the slope. Plants whose mark would reach over the tile's edge
        /// leave none, since the next tile does not know them.
        /// </summary>
        private static void StampWoodland(Stamps s, WorldLayout layout, Woodland.Tile plants, WoodlandField woods, int seed, float ox, float oz, float size)
        {
            const float margin = 7f;
            foreach (Plant p in plants.Plants)
            {
                float x = p.X, z = p.Z, k = p.Scale;
                if (x < ox + margin || z < oz + margin || x > ox + size - margin || z > oz + size - margin) continue;
                switch (p.Kind)
                {
                    case Growth.Spruce:
                    case Growth.Pine:
                    case Growth.Birch:
                    case Growth.Oak:
                    case Growth.DeadTree:
                        if (woods.Cover(x, z) < 0.6f) s.Disc(s.Forest, x, z, 1.2f * k, (p.Kind == Growth.Oak ? 4.4f : 3.2f) * k, 0.9f, seed + 11);
                        break;
                    case Growth.Hazel:
                    case Growth.Bramble:
                    case Growth.Log:
                        if (woods.Cover(x, z) < 0.6f) s.Disc(s.Forest, x, z, 0.8f * k, 2.4f * k, 0.8f, seed + 11);
                        break;
                    case Growth.Boulder:
                        Scree(s, layout, x, z, k, seed);
                        break;
                }
            }
        }

        private static void Scree(Stamps s, WorldLayout layout, float x, float z, float k, int seed)
        {
            s.Disc(s.Dirt, x, z, 0.8f * k, 2.2f * k, 0.55f, seed + 13);
            float gx = layout.HeightAt(x + 2f, z) - layout.HeightAt(x - 2f, z), gz = layout.HeightAt(x, z + 2f) - layout.HeightAt(x, z - 2f);
            float grade = Mathf.Sqrt(gx * gx + gz * gz) * 0.25f, run = Mathf.Min(4.5f, grade * 12f);
            if (run < 1f) return;
            s.Disc(s.Gravel, x, z, 0.5f * k, 1.7f * k, 0.45f, seed + 12);
            float step = run / (grade * 4f * 2f);
            for (int i = 1; i <= 2; i++) s.Disc(s.Gravel, x - gx * step * i, z - gz * step * i, 0.4f * k, 1.9f * k, 0.5f - i * 0.1f, seed + 12);
        }
    }
}
