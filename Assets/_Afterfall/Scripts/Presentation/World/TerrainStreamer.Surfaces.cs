using Afterfall.Domain.Vehicles;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What the ground is made of, for wheels: a coarse copy of what was painted, made by the worker that paints it.
    public sealed partial class TerrainStreamer
    {
        private const int SurfaceCells = 256;
        private const float SurfaceCell = WorldBuilder.TileSize / SurfaceCells;

        /// <summary>The surface that covers most of each cell of a tile (on a worker).</summary>
        private static byte[] Survey(GroundWeights w)
        {
            var cells = new byte[SurfaceCells * SurfaceCells];
            var share = new float[w.Layers];
            for (int z = 0; z < SurfaceCells; z++)
                for (int x = 0; x < SurfaceCells; x++)
                {
                    w.Sample(w.OriginX + (x + 0.5f) * SurfaceCell, w.OriginZ + (z + 0.5f) * SurfaceCell, share);
                    int most = 0;
                    for (int l = 1; l < share.Length; l++)
                        if (share[l] > share[most]) most = l;
                    cells[z * SurfaceCells + x] = (byte)SurfaceOf(most);
                }
            return cells;
        }

        private static RoadSurface SurfaceOf(int layer)
        {
            switch (layer)
            {
                case TerrainSurfaces.Meadow:
                case TerrainSurfaces.DryGrass: return RoadSurface.Grass;
                case TerrainSurfaces.ForestFloor:
                case TerrainSurfaces.Dirt: return RoadSurface.Dirt;
                case TerrainSurfaces.Rock: return RoadSurface.Rock;
                case TerrainSurfaces.Gravel: return RoadSurface.Gravel;
                case TerrainSurfaces.Shore:
                case TerrainSurfaces.Sand: return RoadSurface.Sand;
                case TerrainSurfaces.Snow: return RoadSurface.Snow;
                default: return RoadSurface.Asphalt; // with the paving and the paint of the coast's streets
            }
        }

        /// <summary>What the ground is made of at a point; asphalt where no tile is loaded.</summary>
        public RoadSurface SurfaceAt(Vector3 p)
        {
            p = p.ToWorld();
            int tx = Mathf.FloorToInt(p.x / WorldBuilder.TileSize), tz = Mathf.FloorToInt(p.z / WorldBuilder.TileSize);
            if (tx < 0 || tz < 0 || tx >= _across || tz >= _across || !_tiles.TryGetValue(Key(tx, tz), out Tile t) || t.Surfaces == null) return RoadSurface.Asphalt;
            int x = Mathf.Clamp((int)((p.x - tx * WorldBuilder.TileSize) / SurfaceCell), 0, SurfaceCells - 1);
            int z = Mathf.Clamp((int)((p.z - tz * WorldBuilder.TileSize) / SurfaceCell), 0, SurfaceCells - 1);
            return (RoadSurface)t.Surfaces[z * SurfaceCells + x];
        }
    }
}
