using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What covers the floor of the woods: ferns, bilberries, long grass, stones. It lies at fixed places of its tile like the
    // trees (Woodland.Undergrowth), but there is a lot of it and nobody sees it from afar, so only the tiles round the
    // camera hold it.
    public sealed partial class Woods
    {
        /// <summary>From how near on a tile's floor is grown, and how far off it is let go again (m).</summary>
        private const float FloorComes = 150f, FloorGoes = 330f;
        /// <summary>Marks an index into a tile's floor among what a building covers.</summary>
        private const int OnFloor = 1 << 28;

        private float _floorGone;

        /// <summary>Patches of undergrowth drawn in the last frame (diagnostics, the tour).</summary>
        public int FloorDrawn { get; private set; }

        /// <summary>Grows the floor of the tiles near a place and drops it far from it. Part of the scan; true if one was begun.</summary>
        private bool WatchFloor(Tile tile, float away)
        {
            if (tile.Grove == null) return false;
            if (away > FloorGoes)
            {
                tile.Floor = null;
                return false;
            }
            if (away > FloorComes || tile.Floor != null || tile.FloorPending != null) return false;
            ChunkContent chunk = _layout.IsChunked ? _layout.GetChunk(tile.X, tile.Z) : null;
            if (_layout.IsChunked && chunk == null) return false;
            int tx = tile.X, tz = tile.Z;
            tile.FloorPending = _gc.PrepareScenery(() => PlantFloor(chunk, tx, tz));
            return true;
        }

        /// <summary>Takes over a floor a worker has grown.</summary>
        private void FinishFloors()
        {
            foreach (Tile tile in _tiles.Values)
            {
                if (tile.FloorPending == null || !tile.FloorPending.IsCompleted) continue;
                tile.Floor = tile.FloorPending.Result;
                tile.FloorPending = null;
                _built.Clear();
                ClearUnder(_gc.Session.World);
            }
        }

        private Grove PlantFloor(ChunkContent chunk, int tx, int tz)
        {
            Woodland.Tile floor = _layout.Woods.Undergrowth(_layout, _gc.Session.World.Seed, chunk, tx, tz);
            var found = new List<Stand>(floor == null ? 0 : floor.Plants.Length);
            if (floor != null)
                foreach (Plant p in floor.Plants)
                {
                    Stand s = Make(p.Position, p.Yaw, p.Scale, ModelOf(p), p.Slot);
                    // A patch as wide as a bed lies on the slope, not across it.
                    s.LeanX = Lean(_layout.HeightAt(p.X + 0.9f, p.Z) - _layout.HeightAt(p.X - 0.9f, p.Z));
                    s.LeanZ = Lean(_layout.HeightAt(p.X, p.Z + 0.9f) - _layout.HeightAt(p.X, p.Z - 0.9f));
                    found.Add(s);
                }
            return Sorted(found, tx, tz);
        }

        // Metres over 1.8 m, in steps of a hundredth of the slope.
        private static sbyte Lean(float rise) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(rise / 1.8f, -1.2f, 1.2f) * 100f);
    }
}
