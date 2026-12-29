using System;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Thin lines in the painted textures: one narrower than a texel lights up as a row of dots under a lamp.</summary>
    public sealed class TileTextureTests
    {
        [Test]
        public void ACrackAcrossAFloorTile_IsOneLine([Values(256, 512)] int size)
        {
            const int tiles = 8;
            SurfaceMaps maps = TextureSynth.FloorTiles(size);
            int across = size / tiles, cracked = 0;
            for (int tile = 0; tile < tiles * tiles; tile++)
            {
                int left = tile % tiles * across, bottom = tile / tiles * across, from = across / 4, to = across * 3 / 4;
                // Crevice, column by column through the middle of the tile, where the crack runs from one side to the other.
                float darkest = 1f, faintest = 0f;
                for (int x = from; x < to; x++)
                {
                    float least = 1f;
                    for (int y = across / 6; y < across * 5 / 6; y++) least = Math.Min(least, maps.Detail[((bottom + y) * size + left + x) * 4 + 2]);
                    darkest = Math.Min(darkest, least);
                    faintest = Math.Max(faintest, least);
                }
                if (darkest > 0.95f) continue;
                cracked++;
                Assert.Less(1f - darkest, (1f - faintest) * 1.6f, $"tile {tile}: {1f - faintest:0.000} to {1f - darkest:0.000} deep");
            }
            Assert.Greater(cracked, 0);
        }
    }
}
